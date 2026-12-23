#!/usr/bin/env bash
# Publish the changelog on holey.cc: copy both languages to the HoleyCC project and the server.
#
# Usage: scripts/sync-history.sh [-n]
#   -n  only check the files, compare them with both copies, and show what would be done
#
# The files are CHANGELOG.md and its translation, CHANGELOG.zh-TW.md; translate each new version there
# first, with its heading unchanged.
# The site reads the files on every request, so no restart is needed. It leaves out [Unreleased]. Both files are uploaded under
# temporary names and renamed once their checksums are correct. This never uses sudo: the text is
# public, so the files are readable by every account, including the one the site's container runs as.
# The server, account, and folders are read from .env in the project root (see .env.example).
set -euo pipefail

page_url=https://holey.cc/Tools/ClaudeCodexUsageCompanion/History

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
source "$root/scripts/lib/log-block.sh"
die() { fail "$@"; exit 1; }
usage() { echo "Usage: $0 [-n]" >&2; exit 2; }

dry=''
while getopts n opt; do
  case $opt in n) dry=1 ;; *) usage ;; esac
done
shift $((OPTIND - 1))
[[ $# -eq 0 ]] || usage

# ---- Settings ------------------------------------------------------------------------------------

env_file=$root/.env
[[ -f $env_file ]] || die "no such file: $env_file; copy .env.example to .env and fill it in"
# shellcheck source=/dev/null
source "$env_file"
for var in DEPLOY_HOST DEPLOY_PORT DEPLOY_USER DEPLOY_DIR HOLEYCC_HISTORY_DIR; do
  [[ -n ${!var:-} ]] || die "$var is not set in $env_file"
done
[[ $DEPLOY_PORT =~ ^[0-9]+$ ]] || die "DEPLOY_PORT in $env_file must be a number"
[[ $DEPLOY_DIR =~ ^/[A-Za-z0-9._/-]+[A-Za-z0-9_-]$ ]] || die "DEPLOY_DIR in $env_file must be an absolute path without a trailing slash"
host=$DEPLOY_USER@$DEPLOY_HOST
port=$DEPLOY_PORT
remote_dir=$DEPLOY_DIR
site_dir=$HOLEYCC_HISTORY_DIR

# ---- Check the files -----------------------------------------------------------------------------

en_name=update-history.en-us.md
zh_name=update-history.zh-tw.md
en=$root/CHANGELOG.md
zh=$root/CHANGELOG.zh-TW.md

# The headings of the versions with a date, as the site reads them (HoleyCC Models/AppReleaseNotes.cs).
headings() { sed -nE 's/^## \[([^]]+)\] - ([0-9]{4}-[0-9]{2}-[0-9]{2})[[:space:]]*$/\1 \2/p' "$1"; }
for file in "$en" "$zh"; do
  [[ -f $file ]] || die "no such file: $file"
  (($(stat -c %s "$file") <= 512 * 1024)) || die "$file is over 512 KB; the site would ignore it"
done
versions=$(headings "$en")
version=${versions%% *}
[[ -n $version ]] || die "no released version in $en"
if [[ $(headings "$zh") != "$versions" ]]; then
  diff <(echo "$versions") <(headings "$zh") >&2 || true
  die "the versions or dates in $zh differ from CHANGELOG.md; update the translation first"
fi
en_sum=$(sha256sum <"$en" | cut -d' ' -f1)
zh_sum=$(sha256sum <"$zh" | cut -d' ' -f1)
ok "Both languages have the same versions; the newest is $version."

# ---- Compare with the copies ---------------------------------------------------------------------

[[ -d $(dirname "$site_dir") ]] || die "no such folder: $(dirname "$site_dir")"
copy_local=1
if cmp -s "$en" "$site_dir/$en_name" && cmp -s "$zh" "$site_dir/$zh_name"; then copy_local=''; fi

# One shared connection, so a password is asked at most once.
mux=$(mktemp -d)
opts=(-o ControlMaster=auto -o ControlPath="$mux/s" -o ControlPersist=60)
cleanup() { ssh "${opts[@]}" -p "$port" -O exit "$host" 2>/dev/null || true; rm -rf "$mux"; }
trap cleanup EXIT
# Commands read nothing (ssh -n), so an answer piped to the prompt reaches it.
remote() { ssh -n "${opts[@]}" -p "$port" "$host" "$@"; }

info "Checking the server..."
remote true || die "cannot connect to $host (port $port)"
remote "if test -e $remote_dir; then test -d $remote_dir && test -w $remote_dir; else test -w $(dirname "$remote_dir"); fi" ||
  die "cannot write to $remote_dir on the server"
upload=1
if remote "cd $remote_dir 2>/dev/null && printf '%s\n' '$en_sum  $en_name' '$zh_sum  $zh_name' | sha256sum -c --status >/dev/null 2>&1"; then upload=''; fi

[[ -n $copy_local ]] || ok "The HoleyCC project is up to date."
[[ -n $upload ]] || ok "The server is up to date."

# ---- Copy ----------------------------------------------------------------------------------------

if [[ -n $copy_local || -n $upload ]]; then
  note "To do:"
  [[ -z $copy_local ]] || note "- Copy both files to $site_dir/"
  [[ -z $upload ]] || note "- Upload both files to $host:$remote_dir/ (port $port) and publish them"
  [[ -z $dry ]] || exit 0
  read -rp "Continue? [y/N] " answer || true
  [[ ${answer:-} == [yY] ]] || { note "Cancelled."; exit 1; }
fi
[[ -z $dry ]] || exit 0

if [[ -n $copy_local ]]; then
  mkdir -p "$site_dir"
  cp "$en" "$site_dir/.$en_name.tmp"
  cp "$zh" "$site_dir/.$zh_name.tmp"
  mv -f "$site_dir/.$en_name.tmp" "$site_dir/$en_name"
  mv -f "$site_dir/.$zh_name.tmp" "$site_dir/$zh_name"
  ok "Copied to $site_dir/"
fi

if [[ -n $upload ]]; then
  # Only a new folder gets its mode set; one that exists keeps the mode it was given.
  remote "test -d $remote_dir || { mkdir $remote_dir && chmod 755 $remote_dir; }" || die "cannot create $remote_dir"
  scp -q "${opts[@]}" -P "$port" "$en" "$host:$remote_dir/.$en_name.tmp" || die "the upload of $en_name failed"
  scp -q "${opts[@]}" -P "$port" "$zh" "$host:$remote_dir/.$zh_name.tmp" || die "the upload of $zh_name failed"
  remote "set -e
cd $remote_dir
trap 'rm -f .$en_name.tmp .$zh_name.tmp' EXIT
printf '%s\n' '$en_sum  .$en_name.tmp' '$zh_sum  .$zh_name.tmp' | sha256sum -c --status
chmod 644 .$en_name.tmp .$zh_name.tmp
mv -f .$en_name.tmp $en_name
mv -f .$zh_name.tmp $zh_name" || die "the uploaded files differ or could not be renamed; run the script again"
  ok "Published in $remote_dir/ on the server."
fi

# ---- Check the live site -------------------------------------------------------------------------

info "Checking the live site..."
status=0
for locale in en-us zh-tw; do
  page=$(curl -fsS -m 15 "$page_url/$locale" 2>/dev/null || true)
  # The first heading is the newest version: <h2 id="version-0">Version 1.0.0<span ...
  if [[ $page == *"id=\"version-0\">"*" $version<"* ]]; then
    ok "$page_url/$locale shows $version."
  else
    warn "$page_url/$locale does not show $version. Check that the site mounts $remote_dir and can read it."
    status=1
  fi
done
exit "$status"
