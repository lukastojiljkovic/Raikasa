#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
#
# Runs a command up to <attempts> times, waiting <seconds> between the attempts. It exits 0 at
# the first success, and with the last attempt's exit code when every attempt fails.
#
# nightly.yml runs lychee through it. lychee 0.24.2 retries a request only for a timeout, a reset
# connection and HTTP 429 (lychee-lib/src/retry.rs: a rejected status other than 429 is final),
# so a transient 503 from a host fails the check on its first answer, whatever max_retries says.
# Running the whole check again after a wait is what lets a passing night stay green, while a
# link that is really broken fails every attempt and still fails the night. No status is accepted.
#
# Usage: retry.sh <attempts> <seconds> <command> [args...]
set -uo pipefail

if [ "$#" -lt 3 ] || ! [[ "$1" =~ ^[1-9][0-9]*$ ]] || ! [[ "$2" =~ ^[0-9]+$ ]]; then
  echo "usage: retry.sh <attempts> <seconds> <command> [args...]" >&2
  exit 64
fi
attempts=$1
seconds=$2
shift 2

attempt=1
while true; do
  code=0
  "$@" || code=$?
  if [ "$code" -eq 0 ]; then exit 0; fi
  if [ "$attempt" -ge "$attempts" ]; then exit "$code"; fi
  echo "retry.sh: attempt $attempt of $attempts failed with exit code $code; waiting ${seconds}s" >&2
  sleep "$seconds"
  attempt=$((attempt + 1))
done
