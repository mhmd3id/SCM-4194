#!/usr/bin/env bash
set -euo pipefail

LOG_FILE="evidence/pipeline/pipeline-execution-$(date +%Y%m%d-%H%M%S).log"
mkdir -p evidence/pipeline

exec > >(tee -a "$LOG_FILE") 2>&1

echo "=== [1/7] Git Commit Check ==="
git rev-parse --short HEAD || echo "No git commit yet"

echo "=== [2/7] Restore & Build .NET Solution ==="
dotnet build SCM-4194.sln -c Release

echo "=== [3/7] Execute Automated Unit & Integration Tests ==="
dotnet test SCM-4194.sln -c Release --no-build --logger "console;verbosity=normal"

echo "=== [4/7] Build Version-Tagged Docker Images ==="
TAG="${IMAGE_TAG:-1.0.0}"
docker build -f docker/Dockerfile.capacity -t "availability-service-4194:${TAG}" .
docker build -f docker/Dockerfile.enrolment -t "transaction-service-4194:${TAG}" .

echo "=== [5/7] Load Images into kind Cluster ==="
KIND_CLUSTER="${KIND_CLUSTER_NAME:-kind}"
kind load docker-image "availability-service-4194:${TAG}" --name "$KIND_CLUSTER"
kind load docker-image "transaction-service-4194:${TAG}" --name "$KIND_CLUSTER"

echo "=== [6/7] Apply Kubernetes Manifests & Secrets ==="
: "${JWT_SIGNING_KEY:?JWT_SIGNING_KEY must be set in environment before deploying}"
kubectl apply -f k8s/namespace.yaml
kubectl create secret generic scm-4194-secrets   --namespace=scm-4194   --from-literal=JWT_SIGNING_KEY="$JWT_SIGNING_KEY"   --dry-run=client -o yaml | kubectl apply -f -

kubectl apply -f k8s/capacity-deployment.yaml
kubectl apply -f k8s/capacity-service.yaml
kubectl apply -f k8s/enrolment-deployment.yaml
kubectl apply -f k8s/enrolment-service.yaml

echo "=== [7/7] Verify Rollout & Cluster Status ==="
kubectl rollout status deployment/seat-capacity-service -n scm-4194 --timeout=90s
kubectl rollout status deployment/enrolment-service -n scm-4194 --timeout=90s
kubectl get pods,svc -n scm-4194

echo "=== PIPELINE COMPLETED SUCCESSFULLY ==="
