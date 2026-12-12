// NotesApp CI pipeline
// GitHub -> Jenkins (temporary agent pod) -> Harbor -> GitOps repo (Argo CD deploys)

podTemplate(containers: [
  containerTemplate(name: 'dotnet',   image: 'mcr.microsoft.com/dotnet/sdk:8.0',        command: 'sleep', args: '99d'),
  containerTemplate(name: 'gitleaks', image: 'ghcr.io/gitleaks/gitleaks:latest',        command: 'sleep', args: '99d'),
  containerTemplate(name: 'sonar',    image: 'sonarsource/sonar-scanner-cli:latest',    command: 'sleep', args: '99d'),
  containerTemplate(name: 'depcheck', image: 'owasp/dependency-check:latest',           command: 'sleep', args: '99d'),
  containerTemplate(name: 'kaniko',   image: 'gcr.io/kaniko-project/executor:debug',    command: '/busybox/cat', ttyEnabled: true),
  containerTemplate(name: 'trivy',    image: 'aquasec/trivy:latest',                    command: 'sleep', args: '99d'),
  containerTemplate(name: 'skopeo',   image: 'quay.io/skopeo/stable:latest',            command: 'sleep', args: '99d'),
  containerTemplate(name: 'zap',      image: 'ghcr.io/zaproxy/zaproxy:stable',          command: 'sleep', args: '99d')
]) {

  node(POD_LABEL) {

    env.HARBOR      = 'harbor.16.179.127.84.nip.io'
    env.PROJECT     = 'notesapp'
    env.GITOPS_REPO = 'github.com/Sahilbonde/notesapp-gitops-latest.git'
    env.APP_URL     = 'http://notes.16.179.127.84.nip.io'
    env.TAG         = env.BUILD_NUMBER

    try {

      stage('Checkout') {
        checkout scm
      }

      stage('Unit Test') {
        container('dotnet') {
          dir('backend') {
            sh 'dotnet test NotesApi.Tests'
          }
        }
      }

      stage('Secret Scan - GitLeaks') {
        container('gitleaks') {
          sh 'gitleaks detect --no-git --source . --no-banner --exit-code 1'
        }
      }

      stage('Code Quality - SonarQube') {
        withSonarQubeEnv('sonarqube') {
          container('sonar') {
            sh 'sonar-scanner -Dsonar.host.url=$SONAR_HOST_URL -Dsonar.token=$SONAR_AUTH_TOKEN'
          }
        }
        timeout(time: 5, unit: 'MINUTES') {
          waitForQualityGate abortPipeline: true
        }
      }

      stage('Dependency Check') {
        catchError(buildResult: 'SUCCESS', stageResult: 'UNSTABLE') {
          withCredentials([string(credentialsId: 'nvd-api-key', variable: 'NVD_KEY')]) {
            container('depcheck') {
              sh '''
                /usr/share/dependency-check/bin/dependency-check.sh \
                  --scan backend --format HTML --out dc-report \
                  --project notesapp --nvdApiKey $NVD_KEY \
                  --data /tmp/odc-data --failOnCVSS 9
              '''
            }
          }
        }
      }

      stage('Build Images - Kaniko') {
        container('kaniko') {
          sh '''
            for SVC in backend frontend; do
              /kaniko/executor \
                --context $PWD/$SVC \
                --dockerfile $PWD/$SVC/Dockerfile \
                --no-push --tar-path $PWD/$SVC.tar \
                --destination $HARBOR/$PROJECT/$SVC:$TAG
            done
          '''
        }
      }

      stage('Image Scan - Trivy') {
        container('trivy') {
          sh '''
            for SVC in backend frontend; do
              trivy image --input $PWD/$SVC.tar \
                --severity HIGH,CRITICAL --exit-code 1 --ignore-unfixed
            done
          '''
        }
      }

      stage('Push to Harbor') {
        withCredentials([usernamePassword(credentialsId: 'harbor-robot',
                         usernameVariable: 'H_USER', passwordVariable: 'H_PASS')]) {
          container('skopeo') {
            sh '''
              for SVC in backend frontend; do
                skopeo copy --dest-tls-verify=false \
                  --dest-creds "$H_USER:$H_PASS" \
                  docker-archive:$PWD/$SVC.tar \
                  docker://$HARBOR/$PROJECT/$SVC:$TAG
              done
            '''
          }
        }
      }

      stage('Update GitOps Repo') {
        withCredentials([usernamePassword(credentialsId: 'github-token',
                         usernameVariable: 'G_USER', passwordVariable: 'G_TOKEN')]) {
          sh '''
            rm -rf gitops
            git clone https://$G_USER:$G_TOKEN@$GITOPS_REPO gitops
            cd gitops
            sed -i -E "s#($HARBOR/$PROJECT/backend:).*#\\1$TAG#"  $(grep -rl "$PROJECT/backend:"  . --include=*.yaml)
            sed -i -E "s#($HARBOR/$PROJECT/frontend:).*#\\1$TAG#" $(grep -rl "$PROJECT/frontend:" . --include=*.yaml)
            git config user.email "jenkins@local"
            git config user.name "jenkins"
            git add -A
            git diff --cached --quiet || git commit -m "Update images to build $TAG"
            git push origin HEAD:main
          '''
        }
      }

      stage('DAST - OWASP ZAP') {
        sleep time: 120, unit: 'SECONDS'
        container('zap') {
          sh '''
            mkdir -p /zap/wrk
            zap-baseline.py -t $APP_URL -r zap.html -I || true
            cp /zap/wrk/zap.html $WORKSPACE/zap.html || true
          '''
        }
      }

    } finally {
      archiveArtifacts artifacts: 'dc-report/**, zap.html', allowEmptyArchive: true
    }
  }
}
