// SPDX-License-Identifier: MIT
// retry.sh lets the nightly's link check run again after a transient failure (a 503 that lychee 0.24.2 does not
// retry itself), and must still fail a check that fails every time. It needs bash, which the Ubuntu runners have; a
// machine whose `bash` does not run (no Git Bash, a WSL without a distribution) skips the cases.

import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { test } from "node:test";
import { SCRIPTS } from "./helpers.mjs";

const probe = spawnSync("bash", ["-c", "echo $BASH_VERSION"], { encoding: "utf8" });
const SKIP = probe.status === 0 && probe.stdout.trim() !== "" ? false : "bash is not available";
const SCRIPT = join(SCRIPTS, "retry.sh");

// A command that fails with `code` until it has been run `failures` times, then succeeds. It counts its runs in a file.
function flaky(failures, code = 2) {
  const dir = mkdtempSync(join(tmpdir(), "retry-"));
  const counter = join(dir, "runs.txt");
  writeFileSync(counter, "0");
  const body = `n=$(( $(cat '${counter.replaceAll("\\", "/")}') + 1 )); echo $n > '${counter.replaceAll("\\", "/")}'; if [ "$n" -le ${failures} ]; then exit ${code}; fi`;
  return { dir, runs: () => Number(readFileSync(counter, "utf8")), cmd: ["bash", "-c", body], cleanup: () => rmSync(dir, { recursive: true, force: true }) };
}

function retry(args) {
  const r = spawnSync("bash", [SCRIPT, ...args], { encoding: "utf8" });
  return { code: r.status, out: `${r.stdout}\n${r.stderr}` };
}

test("retry.sh: a command that passes the first time runs once, with no wait", { skip: SKIP }, () => {
  const c = flaky(0);
  try {
    const r = retry(["3", "0", ...c.cmd]);
    assert.equal(r.code, 0, r.out);
    assert.equal(c.runs(), 1);
    assert.doesNotMatch(r.out, /failed/);
  } finally {
    c.cleanup();
  }
});

test("retry.sh: a transient failure passes on a later attempt, and each failed attempt is reported", { skip: SKIP }, () => {
  const c = flaky(2);
  try {
    const r = retry(["3", "0", ...c.cmd]);
    assert.equal(r.code, 0, r.out);
    assert.equal(c.runs(), 3);
    assert.match(r.out, /attempt 1 of 3 failed with exit code 2/);
    assert.match(r.out, /attempt 2 of 3 failed with exit code 2/);
    assert.doesNotMatch(r.out, /attempt 3 of 3/);
  } finally {
    c.cleanup();
  }
});

test("retry.sh: a command that fails every time fails after exactly <attempts> runs, with its own exit code", { skip: SKIP }, () => {
  const c = flaky(99, 2);
  try {
    const r = retry(["3", "0", ...c.cmd]);
    assert.equal(r.code, 2, r.out);
    assert.equal(c.runs(), 3, "a link that is really broken is not retried forever");
    assert.match(r.out, /attempt 2 of 3 failed/);
    assert.doesNotMatch(r.out, /attempt 3 of 3 failed/, "no wait after the last attempt");
  } finally {
    c.cleanup();
  }
});

test("retry.sh: one attempt means no retry, and the exit code is the command's own", { skip: SKIP }, () => {
  const c = flaky(99, 7);
  try {
    const r = retry(["1", "0", ...c.cmd]);
    assert.equal(r.code, 7, r.out);
    assert.equal(c.runs(), 1);
  } finally {
    c.cleanup();
  }
});

test("retry.sh: it waits between attempts", { skip: SKIP }, () => {
  const c = flaky(1);
  try {
    const t = Date.now();
    const r = retry(["2", "1", ...c.cmd]);
    assert.equal(r.code, 0, r.out);
    assert.ok(Date.now() - t >= 1000, "one second was waited between the two attempts");
  } finally {
    c.cleanup();
  }
});

test("retry.sh: arguments reach the command as they are, with their spaces", { skip: SKIP }, () => {
  const r = retry(["2", "0", "bash", "-c", 'test "$1" = "a b  c" && test "$#" -eq 1', "x", "a b  c"]);
  assert.equal(r.code, 0, r.out);
});

test("retry.sh: bad arguments are a usage error (64), never a pass", { skip: SKIP }, () => {
  for (const args of [[], ["3"], ["3", "0"], ["0", "0", "true"], ["x", "0", "true"], ["3", "-1", "true"], ["3", "1.5", "true"], ["", "0", "true"]]) {
    const r = retry(args);
    assert.equal(r.code, 64, `${JSON.stringify(args)}: ${r.out}`);
    assert.match(r.out, /usage: retry\.sh/);
  }
});

// The retries have one source. lychee's own (max_retries, retry_wait_time) live in lychee.toml, where a command-line
// flag would override them, so the nightly passes none; and every external check of the nightly runs through retry.sh,
// the only retry that covers a 503.
const NIGHTLY = join(SCRIPTS, "..", "workflows", "nightly.yml");
const TOML = join(SCRIPTS, "..", "..", "lychee.toml");

test("the nightly's link checks run through retry.sh and pass no retry flag, and lychee.toml sets the retries", { skip: existsSync(NIGHTLY) && existsSync(TOML) ? false : "no nightly.yml or lychee.toml" }, () => {
  const nightly = readFileSync(NIGHTLY, "utf8");
  const lines = nightly.split("\n").filter((l) => /^\s*run: '.*\/lychee" /.test(l) && !/--offline\b/.test(l));
  assert.ok(lines.length >= 2, "the nightly checks the site's links and the docs' links");
  for (const line of lines) {
    assert.match(line, /^\s*run: 'bash \.github\/scripts\/retry\.sh [1-9]\d* \d+ "\$RUNNER_TEMP\/lychee" /, `an external check without retry.sh: ${line.trim()}`);
  }
  assert.doesNotMatch(nightly.split("\n").filter((l) => !/^\s*#/.test(l)).join("\n"), /--max-retries|--retry-wait-time/, "a flag would override lychee.toml");
  const toml = readFileSync(TOML, "utf8").split("\n").filter((l) => !/^\s*#/.test(l)).join("\n");
  assert.match(toml, /^max_retries = \d+$/m);
  assert.match(toml, /^retry_wait_time = \d+$/m);
  assert.doesNotMatch(toml, /^accept\s*=/m, "no status is accepted as valid");
});
