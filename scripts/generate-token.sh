#!/usr/bin/env bash
set -euo pipefail

ROLE="${1:-User}"
EXPIRE_MINUTES="${2:-60}"
ISSUER="${JWT_ISSUER:-SCM-4194-AuthServer}"
AUDIENCE="${JWT_AUDIENCE:-SCM-4194-TrainingApi}"
SECRET="${JWT_SIGNING_KEY:-}"

if [ -z "$SECRET" ]; then
  echo "ERROR: Set JWT_SIGNING_KEY environment variable first (min 32 chars)." >&2
  exit 1
fi

python3 - "$ROLE" "$EXPIRE_MINUTES" "$ISSUER" "$AUDIENCE" "$SECRET" <<'PY'
import base64, hashlib, hmac, json, sys, time

role, exp_min, issuer, audience, secret = sys.argv[1], int(sys.argv[2]), sys.argv[3], sys.argv[4], sys.argv[5]
now = int(time.time())

def b64url(data: bytes) -> str:
    return base64.urlsafe_b64encode(data).rstrip(b"=").decode("ascii")

header = {"alg": "HS256", "typ": "JWT"}
payload = {
    "sub": f"student-2024193-{role.lower()}",
    "role": role,
    "http://schemas.microsoft.com/ws/2008/06/identity/claims/role": role,
    "iss": issuer,
    "aud": audience,
    "iat": now,
    "exp": now + (exp_min * 60)
}

signing_input = f"{b64url(json.dumps(header, separators=(',', ':')).encode())}.{b64url(json.dumps(payload, separators=(',', ':')).encode())}"
sig = hmac.new(secret.encode("utf-8"), signing_input.encode("ascii"), hashlib.sha256).digest()
print(f"{signing_input}.{b64url(sig)}")
PY
