#!/usr/bin/env bash
# Sets the AppHost's user secrets that running FinTrack with Aspire needs, the required ones first, then the optional
# ones, each of which can be skipped.
#
# Usage: Scripts/setup-aspire.sh
#
# Safe to run again. Values already set are shown and kept when the answer is left blank. Anything still missing is
# asked for by the Aspire dashboard when the app starts, and FinTrack waits until it's given.
set -euo pipefail

scripts="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
apphost_project="$scripts/../Src/FinanceTracker.AppHost"
secrets=""

load_secrets() {
    secrets="$(dotnet user-secrets list --project "$apphost_project" 2> /dev/null || true)"
}

# The value set for a key, empty when it isn't
current() {
    printf '%s\n' "$secrets" | awk -v key="$1" 'index($0, key " = ") == 1 { print substr($0, length(key) + 4); exit }'
}

set_secret() {
    dotnet user-secrets set "$1" "$2" --project "$apphost_project" > /dev/null
}

remove_secret() {
    dotnet user-secrets remove "$1" --project "$apphost_project" > /dev/null 2>&1 || true
}

new_key_ring() {
    echo "1:$(openssl rand -base64 32)"
}

heading() {
    printf '\n\033[1m%s\033[0m\n' "$*"
}

# Asks for a plain value, showing the current one, which a blank answer keeps
ask() {
    local key="$1" label="$2" value answer
    value="$(current "$key")"
    read -r -p "$label [${value:-not set}]: " answer
    if [[ -n "$answer" ]]; then
        set_secret "$key" "$answer"
    fi
}

# Asks for a secret without echoing it, saying only whether one is set
ask_hidden() {
    local key="$1" label="$2" state answer
    state="not set"
    if [[ -n "$(current "$key")" ]]; then
        state="set, blank keeps it"
    fi
    read -r -s -p "$label [$state]: " answer
    echo
    if [[ -n "$answer" ]]; then
        set_secret "$key" "$answer"
    fi
}

yes_no() {
    local answer
    read -r -p "$1 [y/N]: " answer
    [[ "$answer" == [yY]* ]]
}

# Makes a key ring when there's none. Replacing one is asked twice, as data saved under it can't be read after
key_ring() {
    local keys_key="$1" id_key="$2" what="$3"
    if [[ -z "$(current "$keys_key")" ]]; then
        set_secret "$keys_key" "$(new_key_ring)"
        set_secret "$id_key" "1"
        echo "Made a new $what. Keep a copy somewhere safe, see Docs/self-hosting/encryption-keys.md."
        return
    fi

    echo "The $what is set."
    if yes_no "Replace it? Anything saved under it can no longer be read"; then
        if yes_no "Sure? This can't be undone"; then
            set_secret "$keys_key" "$(new_key_ring)"
            set_secret "$id_key" "1"
            echo "Replaced. Reset the local database too, as its data can't be read now."
        fi
    fi
}

load_secrets

heading "Required: encryption"
key_ring "Encryption:Keys" "Encryption:CurrentKeyId" "column key ring"

heading "Required: TrueLayer, for bank connections"
if [[ -z "$(current "OpenBanking:TrueLayer:ClientId")" ]] || yes_no "Change TrueLayer's settings?"; then
    environment="sandbox"
    if yes_no "Use live banks rather than the sandbox?"; then
        environment="live"
    fi
    "$scripts/truelayer-env.sh" "--$environment"
fi
load_secrets
ask "OpenBanking:TrueLayer:PublicIpAddress" "This machine's public IP address"

heading "Optional: single sign-on"
load_secrets
if [[ -n "$(current "OIDC:Authority")" ]]; then
    echo "Set up, with $(current "OIDC:Authority")."
    if yes_no "Turn it off?"; then
        remove_secret "OIDC:Authority"
        remove_secret "OIDC:ClientId"
        remove_secret "OIDC:ClientSecret"
    elif yes_no "Change it?"; then
        ask "OIDC:Authority" "Authority"
        ask "OIDC:ClientId" "Client id"
        ask_hidden "OIDC:ClientSecret" "Client secret"
    fi
elif yes_no "Set up single sign-on? The redirect URI is https://localhost:7180/signin-oidc"; then
    ask "OIDC:Authority" "Authority"
    ask "OIDC:ClientId" "Client id"
    ask_hidden "OIDC:ClientSecret" "Client secret"
fi

heading "Optional: scheduled backups"
load_secrets
if [[ -n "$(current "Backups:Path")" ]]; then
    echo "On, into $(current "Backups:Path")."
    if yes_no "Turn them off? The key ring is kept"; then
        remove_secret "Backups:Path"
    else
        ask "Backups:Path" "Folder"
        key_ring "Backups:EncryptionKeys" "Backups:CurrentKeyId" "backup key ring"
    fi
elif yes_no "Turn on scheduled backups? They need PostgreSQL 18's pg_dump and pg_restore on the PATH"; then
    read -r -p "Folder [$HOME/.local/share/FinTrack/backups]: " folder
    set_secret "Backups:Path" "${folder:-$HOME/.local/share/FinTrack/backups}"
    key_ring "Backups:EncryptionKeys" "Backups:CurrentKeyId" "backup key ring"
fi

heading "Required values"
load_secrets
missing=0
for key in Encryption:Keys Encryption:CurrentKeyId OpenBanking:TrueLayer:ClientId \
    OpenBanking:TrueLayer:ClientSecret OpenBanking:TrueLayer:PublicIpAddress; do
    if [[ -n "$(current "$key")" ]]; then
        echo "  set      $key"
    else
        echo "  missing  $key"
        missing=1
    fi
done

if [[ "$missing" -eq 1 ]]; then
    echo "The dashboard asks for what's missing when the app starts."
else
    echo "All set. Restart the AppHost to pick up any changes."
fi
