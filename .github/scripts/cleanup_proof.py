#!/usr/bin/env python3
"""Proves a cleanup branch changes no behaviour, for the cleanup agent (.github/workflows/cleanup.yml).

  cleanup_proof.py --base <ref> --out <dir> [--acorn <node_modules dir>] [--chrome <path>] [--allow <file>]...

Compares HEAD with <ref> (built in a temporary worktree) and sorts the change into the first class
whose proof holds:

  docs      only Markdown changed.
  comments  every changed C# file compiles to byte-identical assemblies (deterministic Release build,
            no PDB), and every changed web file parses the same with comments ignored (same_syntax.mjs).
  refactor  the world fingerprint (rebuild/Tools/Fingerprint) is the same on both builds; when the web
            page changed, its node suites pass and shots.mjs finds nothing on the head it didn't on main.
            Shots are not compared pixel for pixel: two runs of one build differ in a third of them. Test files
            it changed are listed for the reviewer. CI's fast suite runs on the PR as for any other.

A change that touches a path a cleanup may never touch, or fails its class's proof, is `rejected`.
--allow names an allowance file a ratchet run shrinks alongside its change: it is left out of the check
and the proof, which judge the rest. The cleanup agent's workflow never passes it.
Writes <out>/result.json ({"class", "passed", "reasons"}) and <out>/proof.md, the PR's evidence.
Exits 0 when the proof holds, 1 when it does not, 2 on a usage or setup error.
"""

import argparse
import json
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

REPO = Path(subprocess.check_output(["git", "rev-parse", "--show-toplevel"], text=True).strip())
SCRIPTS = Path(__file__).resolve().parent

# Decisions and the rules themselves are Jack's; content numbers and the save fixture are behaviour; the
# proof's own tools are judged by main's copy.
FORBIDDEN_PREFIXES = (
    "documentation/decisions/",
    "rebuild/Sim/Content/",
    "rebuild/Sim.Tests/Fixtures/",
    ".github/",
    "rebuild/Tools/Fingerprint/",
)
FORBIDDEN_FILES = {"principles.md", "principles-code.md", "GLOSSARY.md", "AGENTS.md", "CLAUDE.md", "global.json"}

WEB_SYNTAX = {".js", ".mjs", ".css", ".html"}
# The projects whose assemblies the comments proof compares: the fast suite's solution and the CLI. The
# commit hash would otherwise be stamped into each assembly's version, so no two commits could match.
BUILDS = ["rebuild/tests.slnf", "rebuild/Cli/Cli.csproj"]
BUILD_FLAGS = [
    "--no-incremental",
    "-c",
    "Release",
    "-p:DebugType=none",
    "-p:Deterministic=true",
    "-p:ContinuousIntegrationBuild=true",
    "-p:IncludeSourceRevisionInInformationalVersion=false",
    "-v",
    "quiet",
    "-nologo",
]


def run(cmd, cwd=REPO, check=True, **kw):
    return subprocess.run(cmd, cwd=cwd, check=check, text=True, capture_output=True, **kw)


def changed_files(base):
    out = run(["git", "diff", "--name-status", "--no-renames", f"{base}...HEAD"]).stdout
    return [(line[0], line.split("\t", 1)[1]) for line in out.splitlines() if line.strip()]


def forbidden(path):
    return path in FORBIDDEN_FILES or path.startswith(FORBIDDEN_PREFIXES)


def project_of(path):
    """The .csproj that compiles a C# file: the nearest one above it."""
    d = (REPO / path).parent
    while d != REPO and REPO in d.parents:
        found = sorted(d.glob("*.csproj"))
        if found:
            return found[0]
        d = d.parent
    return None


def build(tree):
    for target in BUILDS:
        r = run(["dotnet", "build", str(tree / target), *BUILD_FLAGS], cwd=tree, check=False)
        if r.returncode:
            raise RuntimeError(f"build of {target} failed in {tree}:\n{r.stdout[-3000:]}{r.stderr[-2000:]}")


def assembly(tree, csproj):
    rel = csproj.relative_to(REPO)
    found = sorted((tree / rel.parent / "bin" / "Release").glob(f"*/{csproj.stem}.dll"))
    return found[0] if found else None


def comments_proof(base_tree, files, acorn, reasons):
    """True when every change is comments or layout: identical assemblies, identical web syntax."""
    cs = [p for s, p in files if p.endswith(".cs")]
    web = [p for s, p in files if Path(p).suffix in WEB_SYNTAX]
    other = [p for s, p in files if not p.endswith((".cs", ".md")) and Path(p).suffix not in WEB_SYNTAX]
    if other:
        reasons.append("not comments only: changes files other than C#, web and Markdown: " + ", ".join(other))
        return False
    if any(s != "M" for s, p in files if not p.endswith(".md")):
        reasons.append("not comments only: adds or deletes a code file")
        return False

    ok = True
    if cs:
        projects = {project_of(p) for p in cs}
        build(base_tree)
        build(REPO)
        for proj in sorted(projects, key=str):
            if proj is None:
                reasons.append("not comments only: a C# file outside any project")
                return False
            before, after = assembly(base_tree, proj), assembly(REPO, proj)
            if before is None or after is None:
                reasons.append(f"not comments only: {proj.relative_to(REPO)} is not built by {', '.join(BUILDS)}")
                return False
            if before.read_bytes() != after.read_bytes():
                reasons.append(f"not comments only: {proj.stem}.dll differs")
                ok = False
            else:
                reasons.append(f"{proj.stem}.dll is byte-identical")
    for p in web:
        if not acorn:
            reasons.append("not comments only: web files changed and no --acorn was given")
            return False
        r = run(["node", str(SCRIPTS / "same_syntax.mjs"), acorn, str(base_tree / p), str(REPO / p)], check=False)
        if r.returncode:
            reasons.append(f"not comments only: {r.stderr.strip()}")
            ok = False
    if ok and web:
        reasons.append(f"{len(web)} web file(s) parse the same with comments ignored")
    return ok


def state_names(tree):
    """The states shots.mjs knows, read from its STATES table."""
    text = (tree / "rebuild/Web/tools/shots.mjs").read_text()
    table = text[text.index("const STATES = {") :]
    table = table[: table.index("\n};")]
    return re.findall(r"^  '?([\w-]+)'?: \{", table, re.M)


def publish(tree, out):
    pub = run(["bash", "rebuild/Web/tools/publish.sh", str(out), "-p:Aot=false"], cwd=tree, check=False)
    if pub.returncode:
        raise RuntimeError(f"publish failed in {tree}:\n{pub.stdout[-3000:]}{pub.stderr[-2000:]}")
    return out / "wwwroot"


def shots(tree, wwwroot, chrome, out, parallel=4):
    """Every state on desktop and phones with motion off, split across `parallel` Chromes (a state takes
    about a minute). Returns the lines shots.mjs complained with (a phone layout that doesn't fit, a
    console error), sorted: main may already have some, so the head is held to the same list."""
    names = state_names(tree)
    procs = []
    for group in (names[i::parallel] for i in range(parallel)):
        if not group:
            continue
        cmd = [
            "node",
            "rebuild/Web/tools/shots.mjs",
            str(wwwroot),
            "--phone",
            "--still",
            "--chrome",
            chrome,
            "--out",
            str(out),
        ]
        for name in group:
            cmd += ["--shot", name]
        procs.append(subprocess.Popen(cmd, cwd=tree, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT))
    logs = [(p.wait(), p.stdout.read()) for p in procs]
    # Without the progress lines (each shot's path, each page's load time).
    return sorted(
        line.strip()
        for code, log in logs
        if code
        for line in log.splitlines()
        if line.strip() and "ready in" not in line and not line.strip().endswith(".png")
    )


def refactor_proof(base, base_tree, files, chrome, work, reasons):
    ok = True
    fp = run(["bash", str(REPO / "rebuild/Tools/Fingerprint/fingerprint.sh"), "--against", base], check=False)
    if fp.returncode == 0:
        reasons.append("world fingerprint is the same: " + fp.stdout.strip().splitlines()[-1])
    else:
        reasons.append("world fingerprint differs:\n" + fp.stdout[-3000:] + fp.stderr[-1000:])
        ok = False

    if any(p.startswith("rebuild/Web/") for s, p in files):
        if not chrome:
            reasons.append("the web page changed and no --chrome was given, so its shots were not compared")
            return False
        # Shots are not compared pixel for pixel: two runs of one build differ in a third of them (the
        # map and drawers settle at their own pace), so a pixel diff would prove nothing. What holds is
        # that the page's node suites pass and shots.mjs finds nothing on the head it didn't on main
        # (a console error, an exception, a phone layout that doesn't fit). A page refactor never merges
        # itself: Jack reviews it.
        suites = run(["bash", "-c", "node --test rebuild/Web/tools/*.test.mjs"], check=False)
        if suites.returncode:
            reasons.append("the page's node suites fail:\n" + (suites.stdout + suites.stderr)[-3000:])
            ok = False
        else:
            reasons.append("the page's node suites pass")
        complaints = {}
        for name, tree in (("base", base_tree), ("head", REPO)):
            root = publish(tree, work / f"web-{name}")
            complaints[name] = shots(tree, root, chrome, work / f"shots-{name}")
            if not any((work / f"shots-{name}").glob("*.png")):
                reasons.append(f"shots.mjs made no shots on {name}:\n" + "\n".join(complaints[name][-40:]))
                return False
        new = sorted(set(complaints["head"]) - set(complaints["base"]))
        if new:
            reasons.append("shots.mjs complains about the head where it doesn't about main:\n" + "\n".join(new))
            ok = False
        else:
            reasons.append(
                f"shots.mjs ran every state on desktop and phones and found nothing new on the head "
                f"({len(complaints['base'])} complaint(s) about main, unchanged)"
            )

    tests = [p for s, p in files if "/Sim.Tests/" in p or p.endswith("Tests.cs") or p.endswith(".test.mjs")]
    if tests:
        reasons.append("test files changed (the reviewer checks no assertion changed): " + ", ".join(tests))
    return ok


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--acorn")
    ap.add_argument("--chrome")
    ap.add_argument("--allow", action="append", default=[], metavar="FILE")
    args = ap.parse_args()
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)

    changed = changed_files(args.base)
    files = [(s, p) for s, p in changed if p not in args.allow]
    allowed = [p for s, p in changed if p in args.allow]
    reasons = []
    if not changed:
        cls, passed, reasons = "rejected", False, ["no change against the base"]
    elif bad := [p for s, p in files if forbidden(p)]:
        cls, passed, reasons = "rejected", False, ["touches paths a cleanup never changes: " + ", ".join(bad)]
    elif all(p.endswith(".md") for s, p in files):
        cls, passed, reasons = "docs", True, [f"{len(files)} Markdown file(s), nothing else"]
    else:
        work = Path(tempfile.mkdtemp())
        base_tree = work / "base-tree"
        run(["git", "worktree", "add", "--detach", str(base_tree), args.base])
        try:
            if comments_proof(base_tree, files, args.acorn, reasons):
                cls, passed = "comments", True
            else:
                cls = "refactor"
                passed = refactor_proof(args.base, base_tree, files, args.chrome, work, reasons)
        except RuntimeError as e:
            print(e, file=sys.stderr)
            return 2
        finally:
            run(["git", "worktree", "remove", "--force", str(base_tree)], check=False)
            shutil.rmtree(work, ignore_errors=True)
        if not passed:
            cls = "rejected"
    if allowed:
        reasons.append("allowance file(s) changed, left to the reviewer: " + ", ".join(allowed))

    (out / "result.json").write_text(json.dumps({"class": cls, "passed": passed, "reasons": reasons}, indent=2))
    lines = [f"**No-behaviour proof: {cls}, {'passed' if passed else 'failed'}** (against `{args.base}`)", ""]
    lines += [
        f"- {r}" if "\n" not in r else f"- {r.splitlines()[0]}\n\n```\n" + "\n".join(r.splitlines()[1:]) + "\n```"
        for r in reasons
    ]
    (out / "proof.md").write_text("\n".join(lines) + "\n")
    print((out / "proof.md").read_text())
    return 0 if passed else 1


if __name__ == "__main__":
    sys.exit(main())
