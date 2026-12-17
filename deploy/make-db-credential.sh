#!/usr/bin/env bash
# Runs ON the server. Generates the app's database password, keeps it in /opt/pharos/secrets/db_password (root only),
# and prints only the SCRAM-SHA-256 verifier, which is safe to paste into the Supabase SQL editor.
set -euo pipefail
umask 077
mkdir -p /opt/pharos/secrets
file=/opt/pharos/secrets/db_password
[ -s "$file" ] || python3 -c "import secrets; print(secrets.token_urlsafe(36), end='')" > "$file"
python3 - "$file" <<'PY'
import base64, hashlib, hmac, os, sys
password = open(sys.argv[1], "rb").read()
salt, rounds = os.urandom(16), 4096
salted = hashlib.pbkdf2_hmac("sha256", password, salt, rounds)
stored = hashlib.sha256(hmac.digest(salted, b"Client Key", "sha256")).digest()
server = hmac.digest(salted, b"Server Key", "sha256")
b64 = lambda b: base64.b64encode(b).decode()
print(f"SCRAM-SHA-256${rounds}:{b64(salt)}${b64(stored)}:{b64(server)}")
PY
