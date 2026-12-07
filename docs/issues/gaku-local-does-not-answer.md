# `http://gaku.local` does not answer: the name resolves to `127.0.0.1`, where nothing listens

## 1. Symptoms

### 1.1 Observed failure

Found on 2026-11-28 by the `waves` run of `scripts/api-traffic.py`.

`http://gaku.local` did not answer, so the run went through the port-forward to `deploy/gaku-api`. The run kept no
error text. On 2026-11-30, with the cluster stopped, WSL resolves the name to `127.0.0.1`, and nothing listens on
port 80 or 443:

```
$ getent hosts gaku.local
127.0.0.1       gaku.local
$ ss -ltn '( sport = :80 or sport = :443 )'
State Recv-Q Send-Q Local Address:Port Peer Address:PortProcess
```

### 1.2 Where it surfaces

| Where | Command | Shows |
| --- | --- | --- |
| WSL shell | `curl -s -o /dev/null -w '%{http_code}\n' http://gaku.local/api/health` | `000`, the connection is refused |
| `scripts/api-traffic.py` | `scripts/api-traffic.py http://gaku.local`, the usage line in the script | `URLError` instead of status codes |
| Browser on Windows | `http://gaku.local` | connection error |

### 1.3 Effect

- Traffic runs cannot go through the Ingress. The port-forward reaches one pod, so Service, Ingress and load balancing
  between replicas stay unmeasured, see [Monitoring §5.5 Limits](../operations/monitoring.md#55-limits).
- `make k8s_test` and `make dast_local` are not affected, see [§2 Root cause](#2-root-cause).

## 2. Root cause

Two hosts files describe two different setups, and neither is complete:

| File | Entry for `gaku.local` | Reaches the Ingress |
| --- | --- | --- |
| Windows, `C:\Windows\System32\drivers\etc\hosts` | `127.0.0.1` | Only while `minikube tunnel` forwards `127.0.0.1:80` and `:443` to the node. No document mentions the tunnel, and none runs |
| WSL, `/etc/hosts` | none | [Infrastructure - Local §3 Deploy](../operations/infra-local.md#3-deploy) says to append `$(minikube ip) gaku.local`. The line is missing, and WSL generates the file itself, as its header says |

`/etc/nsswitch.conf` reads `hosts: files dns`. With no entry in `/etc/hosts`, WSL asks its DNS proxy `10.255.255.254`,
which answers from the Windows hosts file. So WSL gets `127.0.0.1` too, not only the Windows browser. F6 named
`/etc/hosts`; the entry is in the Windows file.

minikube uses the docker driver on Docker Engine inside WSL, so the node `192.168.49.2` is reachable from WSL but not
from Windows.

Neither check notices, because both pin the address themselves instead of resolving the name:

- `make k8s_test`, layer 5 (`infra/k8s/k8s.mk:341`): `curl --resolve gaku.local:80:<minikube ip>`
- `make dast_local` (`infra/k8s/k8s.mk:243`): `docker run --add-host gaku.local:$(minikube ip)`

No commit introduced the problem. Both hosts files live outside the repo.

## 3. Reproduction

### 3.1 Setup

```bash
minikube start    # Gaku and the ingress addon are already installed
```

### 3.2 Surfacing the problem

```bash
getent hosts gaku.local                                                     # 127.0.0.1       gaku.local
curl -s -o /dev/null -w '%{http_code}\n' http://gaku.local/api/health       # 000: nothing listens on 127.0.0.1:80
curl -s -o /dev/null -w '%{http_code}\n' --resolve "gaku.local:80:$(minikube ip)" http://gaku.local/api/health   # 200: the Ingress works
```

### 3.3 Cleanup

```bash
minikube stop    # only if the cluster was stopped before §3.1
```

## 4. Candidate solutions

| # | Option | Buys | Costs |
| --- | --- | --- | --- |
| 1 | Keep the Windows entry and run `minikube tunnel` while needed | WSL and the Windows browser both reach `gaku.local` | A terminal that stays open; asks for sudo for ports 80 and 443; not yet tried under WSL |
| 2 | `192.168.49.2 gaku.local` in `/etc/hosts`, with `generateHosts = false` in `/etc/wsl.conf` | No extra process; matches [Infrastructure - Local §3 Deploy](../operations/infra-local.md#3-deploy) | WSL only, the Windows browser still gets `127.0.0.1`; WSL stops maintaining `/etc/hosts` |
| 3 | No name: pin the address like `make k8s_test` | Nothing to set up | Not for the browser; `scripts/api-traffic.py` needs a `Host` header option |

Whichever option wins, [Infrastructure - Local §3 Deploy](../operations/infra-local.md#3-deploy) has to describe it.

## 5. Status

Open as of 2026-11-30, waiting for a choice in [§4 Candidate solutions](#4-candidate-solutions).

### 5.1 Workaround

`make startup` port-forwards the API to `localhost:8082`; run against `http://localhost:8082`, as the 2026-11-28 run
did.
