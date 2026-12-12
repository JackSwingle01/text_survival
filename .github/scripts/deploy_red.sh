#!/usr/bin/env bash
# Keeps one issue open while the web page fails to deploy (deploy-web.yml's last step):
#
#   deploy_red.sh publish    the publish failed: the page does not build from main
#   deploy_red.sh live       it published, but did not go live: the push to web-dist, Render, or asking Render failed
#   deploy_red.sh green      it went live, or the build was the same as the one live: closes the issue
#
# Reads GITHUB_SHA, RUN_URL, GITHUB_REPOSITORY and GITHUB_REF_NAME. The issue is labelled `deploy-red`, not
# `main-red`: it does not hold the build queue back. A publish failure is a ticket like any other, so triage is
# dispatched for it. Failing to go live is a setting, a bill or an outage, not code, so it is `needs-user` and
# the agents leave it alone.
set -euo pipefail
kind=$1 sha=${GITHUB_SHA:0:7}
open=$(gh issue list --repo "$GITHUB_REPOSITORY" --state open --label deploy-red --limit 1 --json number --jq '.[0].number // empty')
case $kind in
  green)
    [ -z "$open" ] || gh issue close "$open" --repo "$GITHUB_REPOSITORY" --comment "Live again at $sha. $RUN_URL"
    exit 0
    ;;
  publish) line="The web page failed to publish at $sha: it does not build from main. $RUN_URL" ;;
  live) line="The web page published at $sha but did not go live. $RUN_URL" ;;
  *)
    echo "usage: deploy_red.sh publish|live|green" >&2
    exit 2
    ;;
esac
if [ -n "$open" ]; then
  gh issue comment "$open" --repo "$GITHUB_REPOSITORY" --body "$line"
  exit 0
fi
gh label create deploy-red --repo "$GITHUB_REPOSITORY" --color D93F0B \
  --description "The web page is not deploying; the build queue goes on" 2>/dev/null || true
gh label create agent:deploy --repo "$GITHUB_REPOSITORY" --color 5A5A5A \
  --description "Opened by the web page's deploy" 2>/dev/null || true
labels=(--label deploy-red --label agent:deploy)
if [ "$kind" = publish ]; then
  body="$line

https://text-survival-rebuild.onrender.com still serves the last build that went live. The next deploy that goes live closes this issue.

## For the issue agent

Make \`bash rebuild/Web/tools/web-build.sh\` publish again on main. The failed step's log is in the run above.

- **Always a pull request**, naming the merge that broke the publish. A ready PR when the fix only restores the build; a draft when it is a person's call.
- **Acceptance:** \`bash rebuild/Web/tools/web-build.sh -p:Aot=false\` and the AOT publish both succeed."
else
  labels+=(--label needs-user)
  body="$line

https://text-survival-rebuild.onrender.com still serves the last build that went live. The page built; what failed came after: the push to the \`web-dist\` branch, Render (its build minutes, the static site's settings, an outage), or the \`RENDER_API_KEY\` secret it is asked with. The run's failed step says which. Redeploy from Render's dashboard once it is fixed, or run deploy-web.yml again; the next deploy that goes live closes this issue."
fi
url=$(gh issue create --repo "$GITHUB_REPOSITORY" --title "The web page is not deploying" "${labels[@]}" --body "$body")
echo "$url"
if [ "$kind" = publish ]; then
  gh workflow run issue-triage.yml --repo "$GITHUB_REPOSITORY" --ref "$GITHUB_REF_NAME" -f issue="${url##*/}" ||
    echo "Triage was not dispatched; its hourly run picks the issue up."
fi
