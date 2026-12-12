// CI pipeline: GitHub -> Jenkins -> Harbor -> GitOps repo (ArgoCD does the deploy)
pipeline {
  agent any

  environment {
    HARBOR      = 'harbor.local'                 // change to your Harbor host
    PROJECT     = 'three-tier'
    GITOPS_REPO = 'github.com/YOUR_USER/notesapp-gitops.git'
    APP_URL     = 'http://notes.local'           // ingress host, used by ZAP
    TAG         = "${env.BUILD_NUMBER}"
  }

  options { timestamps(); disableConcurrentBuilds() }

  stages {

    stage('Unit Test') {
      steps {
        sh '''
          docker run --rm -v "$PWD/backend":/src -w /src \
            mcr.microsoft.com/dotnet/sdk:8.0 dotnet test NotesApi.Tests
        '''
      }
    }

    stage('Secret Scan - GitLeaks') {
      steps {
        sh '''
          docker run --rm -v "$PWD":/repo ghcr.io/gitleaks/gitleaks:latest \
            detect --source /repo --no-banner --exit-code 1
        '''
      }
    }

    stage('Code Quality - SonarQube') {
      steps {
        withSonarQubeEnv('sonarqube') {          // name set in Jenkins > System
          sh '''
            docker run --rm -e SONAR_HOST_URL -e SONAR_TOKEN="$SONAR_AUTH_TOKEN" \
              -v "$PWD":/usr/src sonarsource/sonar-scanner-cli
          '''
        }
        timeout(time: 5, unit: 'MINUTES') { waitForQualityGate abortPipeline: true }
      }
    }

    stage('Dependency Check') {
      steps {
        sh '''
          mkdir -p dc-report
          docker run --rm -v "$PWD":/src -v "$PWD/dc-report":/report \
            owasp/dependency-check --scan /src/backend --format HTML --out /report \
            --failOnCVSS 9
        '''
      }
    }

    stage('Build Images - Kaniko') {
      steps {
        sh '''
          for SVC in backend frontend; do
            docker run --rm -v "$PWD/$SVC":/workspace -v "$PWD":/out \
              gcr.io/kaniko-project/executor:latest \
              --context /workspace --dockerfile /workspace/Dockerfile \
              --no-push --tar-path /out/$SVC.tar --destination $HARBOR/$PROJECT/$SVC:$TAG
          done
        '''
      }
    }

    stage('Image Scan - Trivy') {
      steps {
        sh '''
          for SVC in backend frontend; do
            docker run --rm -v "$PWD":/work aquasec/trivy:latest image \
              --input /work/$SVC.tar --severity HIGH,CRITICAL --exit-code 1 --ignore-unfixed
          done
        '''
      }
    }

    stage('Push to Harbor') {
      steps {
        withCredentials([usernamePassword(credentialsId: 'harbor-robot',
                         usernameVariable: 'H_USER', passwordVariable: 'H_PASS')]) {
          sh '''
            for SVC in backend frontend; do
              docker run --rm -v "$PWD":/work gcr.io/go-containerregistry/crane:debug sh -c \
                "crane auth login $HARBOR -u $H_USER -p $H_PASS && \
                 crane push /work/$SVC.tar $HARBOR/$PROJECT/$SVC:$TAG"
            done
          '''
        }
      }
    }

    stage('Update GitOps Repo') {
      steps {
        withCredentials([usernamePassword(credentialsId: 'github-pat',
                         usernameVariable: 'G_USER', passwordVariable: 'G_TOKEN')]) {
          sh '''
            rm -rf gitops
            git clone https://$G_USER:$G_TOKEN@$GITOPS_REPO gitops
            cd gitops
            # replaces the tag on any line like: image: harbor.local/three-tier/backend:12
            sed -i -E "s#($HARBOR/$PROJECT/backend:).*#\\1$TAG#"  $(grep -rl "$PROJECT/backend:" . || true)
            sed -i -E "s#($HARBOR/$PROJECT/frontend:).*#\\1$TAG#" $(grep -rl "$PROJECT/frontend:" . || true)
            git config user.email "jenkins@local" && git config user.name "jenkins"
            git commit -am "Update images to build $TAG" && git push
          '''
        }
      }
    }

    stage('DAST - OWASP ZAP') {
      steps {
        // Gives ArgoCD time to sync. For a stricter check, wait on the Argo app health instead.
        sleep time: 120, unit: 'SECONDS'
        sh '''
          mkdir -p zap-report && chmod 777 zap-report
          docker run --rm -v "$PWD/zap-report":/zap/wrk:rw ghcr.io/zaproxy/zaproxy:stable \
            zap-baseline.py -t $APP_URL -r zap.html -I
        '''
      }
    }
  }

  post {
    always {
      archiveArtifacts artifacts: 'dc-report/**, zap-report/**', allowEmptyArchive: true
      sh 'rm -f *.tar'
    }
  }
}
