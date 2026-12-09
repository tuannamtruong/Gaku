# Docs

Documents are grouped by topic.

## 1. Layout

```
docs/
  README.md                       this file
  glossary.md                     terms used across the docs
  architecture/                   how the system is put together
    system-context.md             Gaku and the services around it
    software.md                   projects, layers, a request end to end
    class-diagram.md              class diagram per project
    database.md                   schema
  logic/                          how one feature works inside
    README.md                     index of the folder
    hiking-path-data-flow.md      OSM extract to PostGIS to the map
    osm-regionctl.md              files of the OSM import job and when each runs
    osm-integration.md            Nominatim and Overpass queries
  operations/                     how the system is deployed, run and watched
    infra-local.md                minikube
    infra-aws.md                  Terraform, EKS, RDS
    infra-test-status.md          pass/fail per component, links into test-reports/
    cicd-workflow-local-first.md  local Jenkins
    cicd-workflow-aws.md          Jenkins on AWS
    monitoring.md                 Prometheus, Grafana, metric archive
    ports.md                      localhost ports in use
    test-reports/                 one dated test run per file
  development/                    how to write and edit the code
    code-convention.md            C# and JavaScript rules
    dev-workflow-windows.md       VS Code, Visual Studio and the WSL repo
  issues/                         one bug per file, any topic
  ideas/                          proposals not yet decided or built
  wiki/                           GitHub wiki publish config, not documentation
```

## 2. Where a new document goes

The first rule that matches wins.

1. It describes one bug: `issues/<symptom>.md`, named after what fails, not after the fix.
2. It proposes something not yet built: `ideas/`. Once built, its content moves into the topic document and the
   idea file is deleted.
3. It records one test run: `operations/test-reports/<yyyy-mm-dd>-<subject>.md`.
4. Otherwise, the question the reader arrives with picks the folder:

| Reader's question | Folder |
| --- | --- |
| How is the system put together? | `architecture/` |
| How does one feature work inside? | `logic/` |
| How is it deployed, run and watched? | `operations/` |
| How do I write and edit the code? | `development/` |

Anything that runs, on localhost or on AWS, belongs to `operations/`. A term that more than one document uses goes into
`glossary.md`.

## 3. Moving a document

Other files link documents by path: `CLAUDE.md`, the root `README.md`, `wiki/manifest.txt`, scripts, and other
documents. To move one:

1. Use `git mv`, so the history follows the file.
2. Search the repo for the old file name and fix every hit in the same commit.
3. If the document is published, update its source path in `wiki/manifest.txt` and preview with
   `scripts/publish-wiki.sh`.
