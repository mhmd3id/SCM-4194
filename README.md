# SCM-4194 — Training Microservices & API Integration

- **Student ID:** `2024193`
- **Assignment Number (N):** `4194`
- **Assigned Project:** `Training`
- **Service A:** `Enrolment Service` (REST CRUD + Swagger/OpenAPI, SOAP 1.1 + WSDL, WebSocket, JWT Auth/RBAC, gRPC Client)
- **Service B:** `Seat Capacity Service` (gRPC Server + Capacity & Reservation State + Duplicate Release Guard + Reset)
- **Kubernetes Namespace:** `scm-4194`
- **GitHub Repository (Private):** `SCM-4194`

## Initial Resources & Mandatory Business Rules
- **Initial Capacities:**
  - `4194-R1`: `4214` seats
  - `4194-R2`: `4219` seats
  - `4194-R3`: `4224` seats
- **Rule 1:** One active enrolment per team per course (re-enrolling after cancellation or enrolling in another course is allowed).
- **Rule 2:** Every enrolment must reserve between `1` and `5` seats (enforced on both create and update; `<= 0` or `> 5` is rejected).

## Dependencies & Tooling
- **Runtime / SDK:** .NET 8.0 SDK (`net8.0`) with ASP.NET Core (REST, OpenAPI/Swagger, WebSockets, JWT Bearer Authentication), gRPC (`.proto` / `Grpc.AspNetCore`), and SOAP 1.1 / WSDL (`contracts/service.wsdl`).
- **Containers & Orchestration (when running container/K8s flow):** Docker Desktop (`docker`), `kubectl`, `kind` (on Linux/bash workflow via `scripts/deploy.sh`), and `config/assignment-config.json`.

## Local Execution (Windows PowerShell)
1. Set JWT signing secret in the current session (never commit real or production secrets to Git):
   $env:JWT_SIGNING_KEY = "MySuperStrongLocalSecretKeyForSCM4194_2024193!"
2. Start Service B (SeatCapacityService) on port 5002:
   dotnet run --project src/SeatCapacityService
3. Start Service A (EnrolmentService) on port 5001 (or current local port 5000 when running the local test harness):
   dotnet run --project src/EnrolmentService
4. Generate tokens (User and Admin):
   $UserToken = ./scripts/generate-token.ps1 -Role User -ExpireMinutes 60
   $AdminToken = ./scripts/generate-token.ps1 -Role Admin -ExpireMinutes 60
5. Run automated unit and integration tests:
   dotnet test SCM-4194.sln -c Release

## Container Build & Deployment Commands
- **Dockerfiles:** `docker/Dockerfile.capacity` and `docker/Dockerfile.enrolment`
- **Kubernetes Manifests:** `k8s/namespace.yaml`, `k8s/capacity-deployment.yaml`, `k8s/capacity-service.yaml`, `k8s/enrolment-deployment.yaml`, `k8s/enrolment-service.yaml`, and `k8s/secrets-template.yaml`
- **Automated Deployment Script:** `scripts/deploy.sh` (builds version-tagged images `availability-service-4194` and `transaction-service-4194`, loads images into `kind`, applies manifests and runtime secret in namespace `scm-4194`, verifies rollout, and writes logs to `evidence/pipeline/`).

## Security & External Code Sources
- **Secrets Policy:** No secrets, private keys, or credentials are committed to the repository. Supply `JWT_SIGNING_KEY` at runtime via environment variables or Kubernetes Secrets.
- **External Code Sources:** All assignment logic, test cases, and evidence artifacts were authored for `SCM-4194` using standard .NET 8 / ASP.NET Core / gRPC libraries and course lab specifications (`SCM_Lecture0456_Lab.docx`).
