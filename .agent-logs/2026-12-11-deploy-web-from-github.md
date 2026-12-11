# Deploy the web page from GitHub; Render serves web-dist

Hypothesis: Render's deploys fail because the workspace ran out of build minutes (its log says so for every
deploy since 2026-12-06), spent by a full SDK install and AOT publish on every push to main. Building on GitHub
(free: public repo) and handing Render a prebuilt branch cuts Render's part to a copy; a path filter and a
same-output check cut how often it runs.

- No SDK cache: the install takes about a minute and the folder is 1.7 GB, no quicker to restore.
- The input list is one script, `web_inputs.sh`, read by the deploy and CI's `web build` check.
- The deploy decides against the commit the live build names in `build.txt`, not the push's `before`, so a
  queued run never skips a page change that an earlier run did not deploy.
- An open `deploy-red` issue forces a build: a run after a failed go-live would otherwise find nothing changed.
- `deploy-red` is not `main-red` and is not among CI's main-red needs: Jack asked that it not stop the queue.

Revised: `publish.sh` read RENDER_GIT_COMMIT for build.txt; Render no longer publishes, so git names the commit.

Not verified here: the workflow itself runs only on GitHub. Whether the AOT output is byte-identical across
builds of the same inputs decides whether the same-output skip ever fires; the first runs on main show it.

Follow-up: Jack switches the Render static site to branch `web-dist`, build command blank, publish path
`wwwroot`, and adds the `RENDER_API_KEY` secret.
