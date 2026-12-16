pipeline {
    agent any
    environment {
        IMAGE_TAG = "1.0.${BUILD_NUMBER}"
        KIND_CLUSTER_NAME = "kind"
        JWT_SIGNING_KEY = credentials('scm-4194-jwt-signing-key')
    }
    stages {
        stage('Checkout & Build') {
            steps {
                sh 'dotnet build SCM-4194.sln -c Release'
            }
        }
        stage('Automated Tests') {
            steps {
                sh 'dotnet test SCM-4194.sln -c Release --no-build'
            }
        }
        stage('Build Docker Images') {
            steps {
                sh "docker build -f docker/Dockerfile.capacity -t availability-service-4194:${IMAGE_TAG} ."
                sh "docker build -f docker/Dockerfile.enrolment -t transaction-service-4194:${IMAGE_TAG} ."
            }
        }
        stage('Load into kind & Deploy K8s') {
            steps {
                sh "kind load docker-image availability-service-4194:${IMAGE_TAG} --name ${KIND_CLUSTER_NAME}"
                sh "kind load docker-image transaction-service-4194:${IMAGE_TAG} --name ${KIND_CLUSTER_NAME}"
                sh 'kubectl apply -f k8s/namespace.yaml'
                sh '''
                  kubectl create secret generic scm-4194-secrets                     --namespace=scm-4194                     --from-literal=JWT_SIGNING_KEY="$JWT_SIGNING_KEY"                     --dry-run=client -o yaml | kubectl apply -f -
                '''
                sh 'kubectl apply -f k8s/capacity-deployment.yaml -f k8s/capacity-service.yaml'
                sh 'kubectl apply -f k8s/enrolment-deployment.yaml -f k8s/enrolment-service.yaml'
                sh 'kubectl rollout status deployment/seat-capacity-service -n scm-4194 --timeout=90s'
                sh 'kubectl rollout status deployment/enrolment-service -n scm-4194 --timeout=90s'
            }
        }
    }
    post {
        always {
            sh 'mkdir -p evidence/pipeline && kubectl get pods,svc -n scm-4194 > evidence/pipeline/jenkins-k8s-status.txt || true'
            archiveArtifacts artifacts: 'evidence/pipeline/**', allowEmptyArchive: true
        }
    }
}
