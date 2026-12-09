#!/usr/bin/env python3
"""`play`: the blind playtester's only way into the game (playtest.yml installs it on PATH as `play`).

  play "<command>"    one CLI command, e.g. play "verbs", play "do Forage for fuel", play "wait 60"
  play note "<text>"  a note, stamped with the turn, appended to the play's notes.md

Prints only what the game printed for that command, and appends the command and its output to the
play's transcript (format in playtest_metrics.py). The game's own `help` lists its commands.

Refused, with a message and exit 2, and logged as a `blocked` turn: `--dev`, and save, load, report,
look and quit (also behind `try`). The first four would show the player what the page does not, or
step outside the play; quit would end the game the wrapper keeps running.

One CLI process per play stays up between calls, reading commands from a FIFO, because the game keeps
state between commands that a save does not hold (a fight's log, the receipt after a sleep) and
replaying every command on each call costs seconds a game day. Each call sends `try <command>` and
then `help`: the command's output is what comes between the two echoes. When the process is gone (a
command it could not survive, or the runner lost it), the next call starts it again and replays the
commands the game ran, `commands.txt`, which also replays the play from its seed exactly.

A play ends at death or a win, at PLAYTEST_MAX_DAYS game days past the first, or at
PLAYTEST_MAX_COMMANDS turns; its reason goes to `ended`, and later calls only say the play is over.

Environment: PLAYTEST_CLI (the published CLI), PLAYTEST_SEED, PLAYTEST_DIR (the play's files),
PLAYTEST_MAX_DAYS (default 5), PLAYTEST_MAX_COMMANDS (default 400), PLAYTEST_TIMEOUT (seconds one
command may take, default 600).
"""

import contextlib
import fcntl
import os
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.realpath(__file__)))
from playtest_metrics import CLOCK, HEADER, header, without_try  # noqa: E402

REFUSED_WORDS = {"save", "load", "report", "look", "quit"}
SENTINEL = "help"
OVER = "The play is over: {}. Write any last notes with play note, then stop."


class Play:
    def __init__(self, env):
        self.cli = env["PLAYTEST_CLI"]
        self.seed = env.get("PLAYTEST_SEED", "1")
        self.dir = env["PLAYTEST_DIR"]
        self.max_days = int(env.get("PLAYTEST_MAX_DAYS", "5"))
        self.max_commands = int(env.get("PLAYTEST_MAX_COMMANDS", "400"))
        self.timeout_seconds = float(env.get("PLAYTEST_TIMEOUT", "600"))
        self.offset = 0  # bytes of out.txt already read
        self.proc = None
        os.makedirs(self.dir, exist_ok=True)

    def path(self, name):
        return os.path.join(self.dir, name)

    def read(self, name, default=""):
        try:
            with open(self.path(name)) as f:
                return f.read()
        except OSError:
            return default

    def append(self, name, text):
        with open(self.path(name), "a") as f:
            f.write(text)

    # ---- the transcript ----

    def turns(self):
        return [HEADER.match(line) for line in self.read("transcript.txt").splitlines() if HEADER.match(line)]

    def record(self, status, command, lines):
        turn = len(self.turns())
        self.append("transcript.txt", "\n".join([header(turn, status, command), *lines]) + "\n")
        if status == "ok" and turn > 0:
            self.append("commands.txt", command + "\n")
        return turn

    # ---- the game process ----

    def alive(self):
        # A game this call started is its child, and a child that exits still answers kill(0) until
        # reaped: poll reaps it. One an earlier call started was reaped by init when that call ended.
        if self.proc is not None:
            return self.proc.poll() is None
        try:
            os.kill(int(self.read("pid")), 0)
            return True
        except OSError, ValueError:
            return False

    def start(self):
        """Starts the game and replays the commands it ran; returns the opening's lines."""
        fifo = self.path("in.fifo")
        if not os.path.exists(fifo):
            os.mkfifo(fifo)
        self.offset = os.path.getsize(self.path("out.txt")) if os.path.exists(self.path("out.txt")) else 0
        stdin = os.open(fifo, os.O_RDWR)  # read and write: the pipe never sees its last writer go
        with open(self.path("out.txt"), "ab") as out:
            proc = subprocess.Popen(
                [self.cli, "--seed", str(self.seed)],
                stdin=stdin,
                stdout=out,
                stderr=subprocess.STDOUT,
                start_new_session=True,
            )
        os.close(stdin)
        self.proc = proc
        with open(self.path("pid"), "w") as f:
            f.write(str(proc.pid))
        replay = [f"try {c}" for c in self.read("commands.txt").splitlines()]
        opening, _, ended = self.exchange(replay)
        self.keep_offset()
        if ended:
            raise RuntimeError(f"The game stopped while replaying the play: {opening[-5:]}")
        return opening

    def exchange(self, commands):
        """Sends the commands and the sentinel. Returns the lines up to the sentinel's echo (or to
        the end, when the game stopped first), whether the sentinel came, and whether the game stopped."""
        with open(self.path("in.fifo"), "w") as fifo:
            fifo.write("".join(c + "\n" for c in [*commands, SENTINEL]))
        deadline = time.monotonic() + self.timeout_seconds
        echo = f"> {SENTINEL}\n"
        while True:
            with open(self.path("out.txt"), "rb") as f:
                f.seek(self.offset)
                text = f.read().decode("utf-8", "replace")
            at = text.find(echo)
            if at == 0 or (at > 0 and text[at - 1] == "\n"):
                end = text.find("\n", at + len(echo))
                if end >= 0:
                    self.offset += len(text[: end + 1].encode("utf-8"))
                    return text[:at].splitlines(), True, False
            if not self.alive():
                time.sleep(0.2)  # the last lines a dying process wrote
                with open(self.path("out.txt"), "rb") as f:
                    f.seek(self.offset)
                    text = f.read().decode("utf-8", "replace")
                self.offset += len(text.encode("utf-8"))
                return text.splitlines(), False, True
            if time.monotonic() > deadline:
                self.stop()
                return text.splitlines() + [f"(no answer after {self.timeout_seconds:.0f} s)"], False, True
            time.sleep(0.05)

    def keep_offset(self):
        """The next call reads on from here."""
        with open(self.path("offset"), "w") as f:
            f.write(str(self.offset))

    def stop(self):
        with contextlib.suppress(OSError, ValueError):
            os.killpg(int(self.read("pid")), 9)

    # ---- one call ----

    def ended(self):
        return self.read("ended").strip()

    def end(self, reason):
        with open(self.path("ended"), "w") as f:
            f.write(reason + "\n")

    def note(self, text):
        turn = max(len(self.turns()) - 1, 0)
        self.append("notes.md", f"- turn {turn}: {text}\n")
        return ["Noted."]

    def run(self, command):
        """One call; returns the lines to print and the exit code."""
        command = command.strip()
        if self.ended():
            return [OVER.format(self.ended())], 3
        opening = None
        if not self.alive():
            first = not os.path.exists(self.path("transcript.txt"))
            lines = self.start()
            if first:
                self.record("ok", "(start)", lines)
                opening = lines
        else:
            self.offset = int(self.read("offset") or 0)
        before = [*opening, ""] if opening else []

        refusal = refuse(command)
        if refusal:
            turn = self.record("blocked", command, [refusal])
            return self.limits(turn, before + [refusal]), 2

        sent = f"try {command}"
        lines, answered, stopped = self.exchange([sent])
        echo = lines.index(f"> {sent}") if f"> {sent}" in lines else -1
        lines = lines[echo + 1 :]
        self.keep_offset()

        status, shown, code = "ok", lines, 0
        skipped = [line for line in lines if line.startswith("  (skipped: ")]
        if answered and skipped:
            status, code = "error", 1
            shown = [
                "Error: " + line[len("  (skipped: ") :].removesuffix(")") if line in skipped else line for line in lines
            ]
        elif stopped and any(line.startswith(("You are dead", "You crossed the pass")) for line in lines):
            self.end("died" if any(line.startswith("You are dead") for line in lines) else "won")
        elif stopped and lines and lines[-1].startswith("Error: "):
            status, code = "error", 1
            shown = lines[-1:]
        elif stopped:
            status, code = "crash", 1
            first = next((line for line in lines if line.strip()), "no output")
            shown = [f"The game stopped unexpectedly: {first}"]
        turn = self.record(status, command, lines if status != "error" else shown)
        return self.limits(turn, before + shown), code

    def limits(self, turn, out):
        """Ends the play at its day or command limit; returns what to print."""
        if not self.ended():
            days = [
                int(m.group(1))
                for t in [self.read("transcript.txt")]
                for m in (CLOCK.match(line) for line in t.splitlines())
                if m
            ]
            if days and days[-1] >= days[0] + self.max_days:
                self.end(f"day limit (day {days[-1]})")
            elif turn >= self.max_commands:
                self.end(f"command limit ({turn} commands)")
            if self.ended():
                self.stop()
        if self.ended():
            out = [*out, "", OVER.format(self.ended())]
        return out


def refuse(command):
    """Why `play` will not send the command, or None."""
    if "\n" in command or "\r" in command:
        return "play: one command per call, on one line."
    if "--dev" in command:
        return "play: --dev is not part of this playtest."
    words = without_try(command.split())
    if not words:
        return 'play: give a command, e.g. play "help".'
    if words[0].lower() in REFUSED_WORDS:
        return f"play: '{words[0]}' is not part of this playtest."
    return None


def main(argv, env):
    if len(argv) == 2 and argv[0] == "note":
        play = Play(env)
        print("\n".join(play.note(argv[1].strip())))
        return 0
    if len(argv) != 1:
        print('play: give one command in quotes, e.g. play "help", or a note: play note "..."')
        return 2
    play = Play(env)
    with open(play.path("lock"), "w") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX)
        lines, code = play.run(argv[0])
    print("\n".join(lines))
    return code


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:], os.environ))
