# Jenkins Docker cloud agents block `minikube start` with `Address already in use`

## 1. Symptoms

Not yet observed with the Docker cloud agents, whose change is staged but not committed. Both failures follow from
the configuration in [§2 Root cause](#2-root-cause). The error texts come from the earlier single-agent setup and
from the docker daemon itself.

### 1.1 Observed failure

**Address clash.** With minikube stopped, a build starts an agent, and the agent takes minikube's address
`192.168.49.2`. `minikube start` then fails for as long as that agent exists. The same clash with the earlier single
Jenkins container is recorded in
[container-cannot-reach-minikube.md §2.1.1 Network](../archive/container-cannot-reach-minikube.md#211-network):

```
failed to set up container networking: Address already in use
```

**Missing network.** Before the first `minikube start`, or after `minikube delete`, the `minikube` network does not
exist. Docker creates the agent container but cannot start it. The daemon's message, checked on Docker 29.4.3 with a
network name that does not exist:

```
$ docker run --rm --network issue-no-such-network alpine:latest true
docker: Error response from daemon: failed to set up container networking: network issue-no-such-network not found
```

`docker create` with the same flag succeeds; only the start fails.

### 1.2 Where it surfaces

- **`minikube start`** on the host prints the address clash.
- **The `minikube` network** shows which container holds `.2`:
  ```bash
  docker network inspect minikube --format '{{range .Containers}}{{.Name}} {{.IPv4Address}}{{"\n"}}{{end}}'
  ```
- **The controller log** should show the failed agent start when the network is missing (expected, not yet seen):
  ```bash
  docker logs gaku-jenkins 2>&1 | grep -i 'network minikube not found'
  ```
- **The Jenkins UI** should show the build waiting in the queue with no agent (expected, not yet seen).

### 1.3 Effect

- Every build starts an agent on the `minikube` network, not only `master`. Branch and pull request builds never
  deploy, but they can still take `.2` and block `minikube start` for up to the pipeline's 20-minute timeout.
- Without the network, no build runs at all, including builds that never touch the cluster.
- `make local_up` starts minikube before Jenkins (`startup` in `infra/k8s/k8s.mk`), so the clash comes from stopping
  minikube on its own while Jenkins keeps running and receiving webhooks.

## 2. Root cause

The `gaku-agent` template in `infra/jenkins/local/jenkins.yaml` puts every agent on the `minikube` network from
container creation until removal:

```yaml
dockerTemplateBase:
  image: gaku-jenkins-agent:latest
  network: minikube
```

The network reserves no address range for minikube (`docker network inspect minikube --format '{{json .IPAM}}'`,
2026-11-26):

```
{"Driver":"default","Options":{},"Config":[{"Subnet":"192.168.49.0/24","Gateway":"192.168.49.1"}]}
```

The minikube node container requests `192.168.49.2` as a static address (`IPAMConfig.IPv4Address`). Docker releases
that address when the container stops and gives the lowest free address to the next container that joins. With the
node stopped, the lowest free address is `.2`, and when the node starts again its address is taken.

The single-agent setup had a fix for this that the Docker cloud cannot carry over.
8e9136009355c2cfc4c23ae5737b8a403363ab64 pinned the one Jenkins container at `192.168.49.254`, and
3632ad69a2cd0cbc218c5eb16425f1dd13623366 moved that pin to the static agent service. The staged change removes that
service:

- The installed docker-plugin's template form (`DockerTemplateBase/config.jelly`) has `network` and `macAddress`, but
  no IP address field.
- One fixed address cannot serve up to 3 agents at once (`containerCap: 3`).

Only one stage needs the network. `Deploy to Local K8s` (`infra/jenkins/local/Jenkinsfile:216`) is the only stage that
runs `helm`, and it runs only on `master`.

**Why nothing caught it.** The verification in
[planning-to-implement-docker.md](../planning-to-implement-docker.md#verification) runs builds with minikube up.
The node then holds `.2`, agents get `.3` and above, and every stage passes. The clash needs minikube stopped
while Jenkins runs. That was the state of this machine on 2026-11-26: the `minikube` container had exited 29 hours
earlier, and no container was attached to the network.

**Introduced by** the staged, uncommitted change "Run builds on Docker cloud agents", commit 3 in
[planning-to-implement-docker.md](../planning-to-implement-docker.md#commits). The plan accepted the risk, and
[cicd-workflow-local-first.md §4.3.5 Build agents](../cicd-workflow-local-first.md#435-build-agents) records it.

## 3. Reproduction

Not run while writing this document. Every step is a command, with the expected output in the comment after it.
Run them from the repo root, in order.

### 3.1 Setup

```bash
make jenkins_rebuild          # controller with the local-docker cloud and the gaku-agent template
minikube stop                 # the node stops, docker releases 192.168.49.2
docker network inspect minikube --format '{{range .Containers}}{{.Name}} {{.IPv4Address}}{{"\n"}}{{end}}'
                              # prints nothing: no container holds an address
```

The Jenkins steps trigger builds through the REST API. They need an API token, from Jenkins → your user → Security
→ API Token:

```bash
export JENKINS_AUTH='<user>:<api token>'
JOB=http://localhost:8090/job/gaku/job/master
```

### 3.2 Address clash

An agent started from the agent image takes `.2`, and `minikube start` fails while it exists:

```bash
docker run -d --name issue-agent --network minikube gaku-jenkins-agent:latest sleep infinity
docker inspect -f '{{.NetworkSettings.Networks.minikube.IPAddress}}' issue-agent
                              # 192.168.49.2
minikube start                # fails, the output contains: Address already in use
docker rm -f issue-agent
```

A build's agent takes the same address. The build is stopped right after the check, before `Push to Docker Hub`:

```bash
Q=$(curl -fsS -X POST -u "$JENKINS_AUTH" -D - -o /dev/null "$JOB/build" \
      | awk 'tolower($1) == "location:" {print $2}' | tr -d '\r')
until B=$(curl -fsS -u "$JENKINS_AUTH" "${Q}api/json" | jq -re '.executable.url'); do sleep 2; done
docker network inspect minikube --format '{{range .Containers}}{{.Name}} {{.IPv4Address}}{{"\n"}}{{end}}'
                              # <agent container> 192.168.49.2/24
curl -fsS -X POST -u "$JENKINS_AUTH" "${B}stop"
                              # docker-plugin removes the agent, the network is empty again
```

### 3.3 Missing network

The template points at a network that does not exist. This gives the same failure as `minikube delete` without
deleting the cluster:

```bash
sed -i 's/network: minikube/network: issue-missing-network/' infra/jenkins/local/jenkins.yaml
make jenkins_restart
until curl -fsS -o /dev/null http://localhost:8090/login; do sleep 2; done
Q=$(curl -fsS -X POST -u "$JENKINS_AUTH" -D - -o /dev/null "$JOB/build" \
      | awk 'tolower($1) == "location:" {print $2}' | tr -d '\r')
sleep 30
curl -fsS -u "$JENKINS_AUTH" "${Q}api/json" | jq -r '.why'
                              # the build is still queued: no gaku-agent came online
docker logs gaku-jenkins --since 2m 2>&1 | grep 'network issue-missing-network not found'
                              # failed to set up container networking: network issue-missing-network not found
docker ps -a --filter ancestor=gaku-jenkins-agent:latest --format '{{.Names}} {{.Status}}'
                              # agent containers in state Created, if docker-plugin leaves them behind
```

### 3.4 Cleanup

Cancel the queued build before restoring the template. Jenkins keeps the queue across a restart, and the build would
otherwise get an agent on `minikube` while minikube is still stopped.

```bash
curl -sS -X POST -u "$JENKINS_AUTH" "http://localhost:8090/queue/cancelItem?id=$(basename "$Q")"
sed -i 's/network: issue-missing-network/network: minikube/' infra/jenkins/local/jenkins.yaml
git diff --quiet -- infra/jenkins/local/jenkins.yaml && echo restored
                              # restored: the file matches the staged version again
make jenkins_restart
docker rm -f issue-agent 2>/dev/null
docker ps -a -q --filter ancestor=gaku-jenkins-agent:latest | xargs -r docker rm -f
                              # removes agents left by §3.3, and any running agent, so run it with no builds going
minikube start
docker network inspect minikube --format '{{range .Containers}}{{.Name}} {{.IPv4Address}}{{"\n"}}{{end}}'
                              # minikube 192.168.49.2/24
```

## 4. Candidate solutions

| Option | Gains | Costs |
| --- | --- | --- |
| A. Agents join `minikube` only in the Deploy stage ([§5.2 Proposed fix](#52-proposed-fix)) | Fixes both failures. Non-`master` builds no longer depend on minikube | About 5 lines in the Deploy stage; Deploy fails fast if minikube is stopped |
| B. Keep the staged setup and its documented risk | No change | Both failures stay |
| C. Recreate the `minikube` network with `--ip-range 192.168.49.128/25` | Agents never get `.2` | `minikube delete` recreates the network without the range. Unverified whether `minikube start` accepts a network created by hand. The missing-network failure stays |
| D. Return to one static agent at `192.168.49.254` | Known to work since 8e9136009355c2cfc4c23ae5737b8a403363ab64 | Gives up a fresh agent per build, the goal of the Docker cloud change, and brings back `agent.groovy` and the secret handoff |

## 5. Status

Open as of 2026-11-26. The Docker cloud change is staged but not committed. Still to decide: fold option A into that
commit, or make it a separate commit after it.

### 5.1 Workaround

- Start minikube before Jenkins, as `make local_up` does, and stop Jenkins (`make jenkins_down`) before stopping
  minikube.
- If `minikube start` fails with `Address already in use`, find the agent with the `docker network inspect` command
  in [§1.2 Where it surfaces](#12-where-it-surfaces). Abort its build or wait for it to finish, then run
  `minikube start` again.
- After `minikube delete`, run `minikube start` and `make jenkins_down jenkins_up` before the next build. The second
  step also loads the new cluster's kubeconfig.

### 5.2 Proposed fix

Option A from [§4 Candidate solutions](#4-candidate-solutions).

`infra/jenkins/local/jenkins.yaml`: delete `network: minikube`. Agents then start on docker's default `bridge`
network, which reaches GitHub for the checkout. The `attach` connector starts the agent process with `docker exec`,
so the controller needs no network path to the agent.

`infra/jenkins/local/Jenkinsfile`, Deploy stage:

```groovy
stage('Deploy to Local K8s') {
    when { branch 'master' }
    steps {
        sh '''
            [ "$(docker inspect -f '{{.State.Running}}' minikube 2>/dev/null)" = true ] \
                || { echo "minikube is not running"; exit 1; }
            docker network connect minikube "$(cat /etc/hostname)"
        '''
        withCredentials([file(credentialsId: 'kubeconfig', variable: 'KUBECONFIG')]) {
            sh """
                helm upgrade --install gaku ...   // unchanged
            """
        }
    }
}
```

- The check stops Deploy before the connect. With minikube stopped, the connect would take `.2` for the rest of the
  build.
- While minikube runs it holds `.2`, so the connect gives the agent another address.
- `/etc/hostname` holds the container's short ID, because the template sets no `hostname`. `docker network connect`
  accepts it. The agent already has the docker socket and group `1001`.
- The name `minikube` resolves after the connect. This was checked on Docker 29.4.3 with a scratch network. A container
  started on `bridge` uses the host's resolver (`nameserver 10.255.255.254`). After `docker network connect` it
  switches to docker's embedded resolver (`127.0.0.11`) and resolves containers on the joined network by name.
- There is no disconnect step. Docker-plugin removes the agent when the build ends, which frees the address, and only
  the pipeline's `post { always }` block runs after Deploy.

Docs to update with the fix, in `docs/cicd-workflow-local-first.md`:

- [§4.3.2 Jenkins-Agent kubeconfig](../cicd-workflow-local-first.md#432-jenkins-agent-kubeconfig) says the agent
  "runs on the `minikube` docker network".
- The third bullet of [§4.3.5 Build agents](../cicd-workflow-local-first.md#435-build-agents) describes the risk this
  fix removes.

Verification:

1. With minikube stopped, build a branch other than `master`. The build passes, and `docker network inspect minikube`
   lists no agent while it runs.
2. With minikube running, build `master`. Deploy passes, and during Deploy the agent appears on the network at an
   address other than `.2`.
3. With minikube stopped, build `master`. Deploy fails with `minikube is not running`, and `minikube start` succeeds
   right after.
