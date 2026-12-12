# NotesApp - Three-Tier App for the RKE2 DevSecOps Pipeline

| Tier | Folder | Tech | Port |
|---|---|---|---|
| Frontend | `frontend/` | HTML/JS on NGINX (non-root) | 8080 |
| Backend | `backend/NotesApi` | .NET 8 Web API | 8080 |
| Database | (cluster) | MongoDB | 27017 |

## 1. Test on your laptop
```
docker compose up --build
```
Open http://localhost:8080 and add a note.

## 2. Backend settings (environment variables)
| Variable | Meaning | Example |
|---|---|---|
| `MONGO_URI` | MongoDB connection string | `mongodb://user:pass@mongo:27017/?authSource=admin` |
| `MONGO_DB` | Database name | `notesdb` |

Keep `MONGO_URI` in a Secret (later from Vault). Never commit it.

API: `GET /api/notes`, `POST /api/notes`, `PUT /api/notes/{id}`, `DELETE /api/notes/{id}`, `GET /health`

## 3. Repos
- **App repo** (this folder): code, Dockerfiles, Jenkinsfile
- **GitOps repo** (separate): your Kubernetes YAML. Jenkins edits only the image tags in it.

## 4. Your Kubernetes tasks (write the YAML yourself)
Use namespace `notesapp`. Image names: `harbor.local/three-tier/frontend:<tag>` and `.../backend:<tag>`.

1. **Namespace** `notesapp`.
2. **Image pull secret** for Harbor (or use `registries.yaml` on the nodes).
3. **MongoDB**
   - StatefulSet, 1 replica, image `mongo:7`, PVC 2Gi on the `longhorn` StorageClass mounted at `/data/db`
   - Headless Service named `mongo`, port 27017
   - Root user and password come from a Secret
4. **Backend**
   - Deployment, 2 replicas, image from Harbor, container port 8080
   - Env `MONGO_URI` from the Secret, `MONGO_DB=notesdb`
   - Readiness and liveness probes on `GET /health`
   - CPU/memory requests and limits, run as non-root, read-only root filesystem
   - ClusterIP Service named **`backend`**, port 8080 (nginx.conf uses this name)
5. **Frontend**
   - Deployment, 2 replicas, container port 8080, probe on `/healthz`
   - Same resource limits and non-root settings
   - ClusterIP Service named `frontend`, port 80 -> 8080
6. **NetworkPolicies**
   - Default deny all in the namespace
   - Allow ingress controller -> frontend
   - Allow frontend -> backend (8080)
   - Allow backend -> mongo (27017) only
   - Allow DNS egress
7. **Ingress** (class `nginx`) for host `notes.local` -> Service `frontend`, with TLS and ModSecurity + OWASP CRS enabled (via annotations or ConfigMap)
8. **ArgoCD Application** pointing to the GitOps repo, with automated sync, self-heal and prune
9. **Monitoring**: ServiceMonitor or scrape for the app, a Grafana dashboard, and Loki for the logs of the `notesapp` namespace

Send me your YAML when ready and I will review it.

## 5. Jenkins setup checklist
- Plugins: Git, Pipeline, Credentials Binding, SonarQube Scanner
- Credentials: `harbor-robot` (username/password), `github-pat` (username/token)
- SonarQube server named `sonarqube` in Jenkins settings
- Jenkins user can run `docker`
- Edit the `environment` block at the top of the Jenkinsfile (Harbor host, GitOps repo, app URL)
- GitHub webhook: `http://<jenkins>:8080/github-webhook/`
