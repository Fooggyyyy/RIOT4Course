pipeline {
    agent any

    options {
        timestamps()
        skipDefaultCheckout(true)
    }

    environment {
        IMAGE_NAME     = 'delivery-server'
        IMAGE_TAG      = "${env.BUILD_NUMBER}"
        K8S_NAMESPACE  = 'delivery'
        DEPLOYMENT     = 'riot-server'
        CONTAINER_NAME = 'server'
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Restore') {
            steps {
                script {
                    restoreProject('Server/Server/Server.csproj')
                    restoreProject('Server/Replica.Tests/Replica.Tests.csproj')
                    restoreProject('Server/PubSub.Tests/PubSub.Tests.csproj')
                    restoreProject('Server/Consensus.Tests/Consensus.Tests.csproj')
                    restoreProject('Server/Docker.Tests/Docker.Tests.csproj')
                    restoreProject('Client/Client.Tests/Client.Tests.csproj')
                }
            }
        }

        stage('Build') {
            steps {
                script {
                    runCmd('dotnet build Server/Server/Server.csproj --configuration Release --no-restore')
                }
            }
        }

        stage('Test') {
            steps {
                script {
                    // Если какой-то тест упадёт — Pipeline остановится; Package/Deploy не выполнятся.
                    runCmd('dotnet test Server/Replica.Tests/Replica.Tests.csproj --configuration Release --logger "trx;LogFileName=replica.trx"')
                    runCmd('dotnet test Server/PubSub.Tests/PubSub.Tests.csproj --configuration Release --logger "trx;LogFileName=pubsub.trx"')
                    runCmd('dotnet test Server/Consensus.Tests/Consensus.Tests.csproj --configuration Release --logger "trx;LogFileName=consensus.trx"')
                    runCmd('dotnet test Server/Docker.Tests/Docker.Tests.csproj --configuration Release --logger "trx;LogFileName=docker.trx"')
                    runCmd('dotnet test Client/Client.Tests/Client.Tests.csproj --configuration Release --logger "trx;LogFileName=client.trx"')
                }
            }
            post {
                always {
                    archiveArtifacts artifacts: '**/TestResults/*.trx', allowEmptyArchive: true
                }
            }
        }

        stage('Package') {
            steps {
                script {
                    runCmd("docker build -f Server/Server/Dockerfile -t ${env.IMAGE_NAME}:${env.IMAGE_TAG} -t ${env.IMAGE_NAME}:lr8 .")
                    runCmd('docker images')
                }
            }
        }

        stage('Deploy') {
            steps {
                script {
                    // Образ нужен в демоне Minikube (не только в Docker Desktop).
                    runCmd("minikube image load ${env.IMAGE_NAME}:${env.IMAGE_TAG}")
                    runCmd("kubectl set image deployment/${env.DEPLOYMENT} ${env.CONTAINER_NAME}=${env.IMAGE_NAME}:${env.IMAGE_TAG} -n ${env.K8S_NAMESPACE}")
                    runCmd("kubectl rollout status deployment/${env.DEPLOYMENT} -n ${env.K8S_NAMESPACE} --timeout=300s")
                    runCmd("kubectl get deployments,pods -n ${env.K8S_NAMESPACE}")
                }
            }
        }
    }

    post {
        success {
            echo "Pipeline OK. Image ${env.IMAGE_NAME}:${env.IMAGE_TAG} deployed to ${env.K8S_NAMESPACE}/${env.DEPLOYMENT}."
        }
        failure {
            echo 'Pipeline FAILED. Check which stage stopped (Test blocks Package/Deploy).'
        }
    }
}

def restoreProject(String project) {
    runCmd("dotnet restore ${project}")
}

def runCmd(String command) {
    if (isUnix()) {
        sh command
    } else {
        bat command
    }
}
