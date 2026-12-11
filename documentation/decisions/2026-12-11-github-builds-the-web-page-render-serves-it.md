Last modified: 2026-12-11

# GitHub builds the web page; Render serves it

The Render static site built main itself on every push: a .NET SDK and wasm-tools install and an AOT publish,
five to nine minutes each, for every merge, including those that changed only docs or comments. The agent queue
merges a dozen a day, and on 2026-12-06 the workspace ran out of build minutes; every deploy after was refused
until the billing period reset. Now `.github/workflows/deploy-web.yml` publishes the page on GitHub's runners,
which cost nothing on a public repo, and only when something the page is built from changed. It force-pushes the
page as the one commit of a `web-dist` branch, and Render serves that branch with no build. Render static sites
deploy only from a git branch, so the branch is the handoff. A build identical to the live one, save its
`build.txt`, is not pushed. The deploy is a GitHub deployment of main's commit, and a failure opens a `deploy-red`
issue that does not hold the build queue back, as Jack chose: a page that will not deploy does not break
what the agents build on. CI's `web build` check publishes the interpreter build on PRs that reach the page, so a
page that does not build is caught before the merge. GitHub Pages would have removed Render altogether; Jack
kept Render for now.
