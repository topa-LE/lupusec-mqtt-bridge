#!/usr/bin/env bash
set -Eeuo pipefail
export LC_ALL=C
umask 077

BASE="$(cd "$(dirname "$0")" && pwd)"
IMAGE="${1:-lupusec-mqtt-bridge:1.0.1}"
STAMP="$(date +%Y%m%d-%H%M%S)-$$"
WORK="${HOME}/logs/lupusec2mqtt/integration-$STAMP"
NET="lupusec-test-$STAMP"
PANEL="$NET-panel"
BROKER="$NET-broker"
BRIDGE="$NET-bridge"

PYTHON="python@sha256:bc21b0346f531d55bcf3759f1f03df668fa0f0ba6bb1f5fa50f395f9dd680ea7"
MOSQUITTO="eclipse-mosquitto@sha256:81a6193ae693942a3231cd3ac52875b02b7e3a19da671b2fb4b55cc874c5b279"

PASS=0
PHASE="Preflight"
NETWORK_CREATED=0
START="$(date +%s)"

mkdir -p "$WORK"
exec > >(tee -a "$WORK/integration.log") 2>&1

cleanup() {
    RC=$?
    set +e

    for C in "$BRIDGE" "$PANEL" "$BROKER"; do
        docker logs "$C" > "$WORK/$C.log" 2>&1
        docker rm -f "$C" >/dev/null 2>&1
    done

    if [ "$NETWORK_CREATED" -eq 1 ]; then
        docker network rm "$NET" >/dev/null 2>&1
    fi

    echo
    echo "=========================================="
    echo " INTEGRATION TEST RESULT"
    echo "=========================================="
    if [ "${2:-}" = "--certificate-only" ]; then
        echo "PASS: $PASS/4"
    else
        echo "PASS: $PASS/7"
    fi

    if [ "$RC" -eq 0 ]; then
        echo "FAIL: 0"
        echo "RESULT: PASS"
    else
        echo "FAIL: $PHASE"
        echo "RESULT: FAIL"
        tail -n 25 "$WORK/$BRIDGE.log" 2>/dev/null
    fi

    echo "Duration: $(($(date +%s)-START)) seconds"
    echo "Logs: $WORK"
    echo "COPY END - STEP 23.11.4"
    exit "$RC"
}
trap cleanup EXIT

pass() {
    printf '\033[32m[PASS]\033[0m %s\n' "$*"
    PASS=$((PASS+1))
}

echo "=========================================="
echo " COPY START - STEP 23.11.4"
echo " AUTOMATED DOCKER INTEGRATION TEST"
echo "=========================================="

echo "[1/7] Validate prerequisites"

python3 "$BASE/validate-fixtures.py"

for IMG in "$IMAGE" "$PYTHON" "$MOSQUITTO"; do
    docker image inspect "$IMG" >/dev/null
done

pass "Fixtures and local Docker images verified"

echo "[2/7] Prepare isolated test environment"
PHASE="Test environment"

openssl req -x509 -newkey rsa:2048 -nodes \
    -keyout "$WORK/panel.key" \
    -out "$WORK/panel.crt" \
    -days 1 \
    -subj "/CN=test-panel" \
    -addext "subjectAltName=DNS:test-panel" \
    > "$WORK/openssl.log" 2>&1

PIN="$(openssl x509 -in "$WORK/panel.crt" \
    -noout -fingerprint -sha256 | cut -d= -f2)"

cat > "$WORK/mosquitto.conf" <<'CONF'
listener 1883 0.0.0.0
allow_anonymous true
persistence false
log_dest stdout
log_type all
connection_messages true
CONF

chmod 644 "$WORK/mosquitto.conf"

python3 - "$WORK" "$PIN" <<'PY'
import copy
import json
import sys
from pathlib import Path

root = Path(sys.argv[1])
pin = sys.argv[2]

nested = {
    "Lupusec": {
        "Url": "https://test-panel",
        "Login": "test",
        "Password": "test",
        "CertificateSha256": pin,
        "MockMode": False
    },
    "Mqtt": {
        "Server": "test-broker",
        "Port": 1883,
        "ReadOnly": True
    },
    "PollFrequencyInSeconds": 30,
    "DiagnosticsEnabled": False,
    "Serilog": {
        "MinimumLevel": {
            "Default": "Information"
        }
    }
}

def flatten(data, prefix=""):
    result = {}
    for key, value in data.items():
        name = f"{prefix}:{key}" if prefix else key
        if isinstance(value, dict):
            result.update(flatten(value, name))
        else:
            result[name] = value
    return result

invalid = copy.deepcopy(nested)
del invalid["Lupusec"]["Url"]

wrong_pin = copy.deepcopy(nested)
wrong_pin["Lupusec"]["CertificateSha256"] = "0" * 64

for name, data in {
    "nested": nested,
    "flat": flatten(nested),
    "invalid": invalid,
    "wrong-pin": wrong_pin
}.items():
    (root / f"{name}.json").write_text(
        json.dumps(data, indent=2) + "\n"
    )
PY

docker network create --internal "$NET" >/dev/null
NETWORK_CREATED=1

docker run -d --pull never \
    --name "$BROKER" \
    --network "$NET" \
    --network-alias test-broker \
    --mount "type=bind,src=$WORK/mosquitto.conf,dst=/mosquitto/config/mosquitto.conf,readonly" \
    "$MOSQUITTO" >/dev/null

docker run -d --pull never \
    --name "$PANEL" \
    --network "$NET" \
    --network-alias test-panel \
    --user 0:0 \
    --mount "type=bind,src=$BASE/mock-panel.py,dst=/test/panel.py,readonly" \
    --mount "type=bind,src=$BASE/fixtures,dst=/test/fixtures,readonly" \
    --mount "type=bind,src=$WORK/panel.crt,dst=/test/panel.crt,readonly" \
    --mount "type=bind,src=$WORK/panel.key,dst=/test/panel.key,readonly" \
    "$PYTHON" \
    python -u /test/panel.py >/dev/null

sleep 2

for C in "$PANEL" "$BROKER"; do
    test "$(docker inspect -f '{{.State.Running}}' "$C")" = true
done

pass "Isolated HTTPS panel and MQTT broker running"

start_bridge() {
    docker rm -f "$BRIDGE" >/dev/null 2>&1 || true

    docker run -d --pull never \
        --name "$BRIDGE" \
        --network "$NET" \
        --network-alias test-bridge \
        --restart no \
        --security-opt no-new-privileges:true \
        -e ASPNETCORE_ENVIRONMENT=Production \
        -e ASPNETCORE_URLS=http://0.0.0.0:8080 \
        --mount "type=bind,src=$WORK/$1.json,dst=/data/options.json,readonly" \
        "$IMAGE" >/dev/null
}

probe_diagnostics() {
    docker run --rm --pull never \
        --network "$NET" \
        "$PYTHON" python -c '
import urllib.request
import urllib.error
try:
    urllib.request.urlopen(
        "http://test-bridge:8080/", timeout=3
    )
except urllib.error.HTTPError as error:
    if error.code == 404:
        raise SystemExit(0)
raise SystemExit(1)
' >/dev/null 2>&1
}

runtime_test() {
    local CONFIG="$1"
    local READY=0

    docker logs "$PANEL" > "$WORK/panel-before-$CONFIG.log" 2>&1
    docker logs "$BROKER" > "$WORK/broker-before-$CONFIG.log" 2>&1

    local PCOUNT BCOUNT
    PCOUNT="$(wc -l < "$WORK/panel-before-$CONFIG.log")"
    BCOUNT="$(wc -l < "$WORK/broker-before-$CONFIG.log")"

    start_bridge "$CONFIG"

    for i in $(seq 1 25); do
        if [ "$(docker inspect -f '{{.State.Running}}' "$BRIDGE")" != true ]; then
            echo "[FAIL] Bridge exited during startup"
            return 1
        fi

        if probe_diagnostics; then
            READY=1
            break
        fi

        sleep 1
    done

    test "$READY" -eq 1
    sleep 3

    docker logs "$BRIDGE" > "$WORK/bridge-$CONFIG.log" 2>&1
    docker logs "$PANEL" > "$WORK/panel-$CONFIG.log" 2>&1
    docker logs "$BROKER" > "$WORK/broker-$CONFIG.log" 2>&1

    tail -n "+$((PCOUNT+1))" "$WORK/panel-$CONFIG.log" \
        > "$WORK/panel-new-$CONFIG.log"

    tail -n "+$((BCOUNT+1))" "$WORK/broker-$CONFIG.log" \
        > "$WORK/broker-new-$CONFIG.log"

    for ENDPOINT in deviceListGet deviceGet recordListGet \
        deviceListPSSGet panelCondGet; do
        grep -F "$ENDPOINT" "$WORK/panel-new-$CONFIG.log"
    done

    grep -Ei 'Received PUBLISH from Lupusec2Mqtt' \
        "$WORK/broker-new-$CONFIG.log"

    if grep -Ei 'Received SUBSCRIBE from Lupusec2Mqtt' \
        "$WORK/broker-new-$CONFIG.log"; then
        echo "[FAIL] Unexpected MQTT command subscription"
        return 1
    fi

    if grep -Ei 'BLOCKED POST|HTTP 405|HTTP 503' \
        "$WORK/panel-new-$CONFIG.log"; then
        echo "[FAIL] Unexpected panel request"
        return 1
    fi

    test "$(docker inspect -f '{{.State.Running}}' "$BRIDGE")" = true

    echo "[OK] Diagnostics HTTP 404"
    echo "[OK] MQTT publications observed"
    echo "[OK] No MQTT command subscriptions"
}

if [ "${2:-}" != "--certificate-only" ]; then
echo "[3/7] Test nested JSON configuration"
PHASE="Nested JSON runtime"

runtime_test nested

pass "Nested configuration and runtime communication"

echo "[4/7] Test flat JSON configuration"
PHASE="Flat JSON runtime"

runtime_test flat

pass "Flat configuration and runtime communication"

echo "[5/7] Reject missing required configuration"
PHASE="Configuration rejection"

start_bridge invalid

for i in $(seq 1 15); do
    if [ "$(docker inspect -f '{{.State.Running}}' "$BRIDGE")" = false ]; then
        break
    fi
    sleep 1
done

test "$(docker inspect -f '{{.State.Running}}' "$BRIDGE")" = false
test "$(docker inspect -f '{{.State.ExitCode}}' "$BRIDGE")" -ne 0

docker logs "$BRIDGE" > "$WORK/invalid-config.log" 2>&1
grep -F "Invalid bridge configuration" "$WORK/invalid-config.log"

pass "Missing panel URL rejected"

fi

echo "[6/7] Reject incorrect certificate fingerprint"
PHASE="Certificate pin rejection"


# Stop any previous bridge before taking the baseline.
docker rm -f "$BRIDGE" >/dev/null 2>&1 || true
sleep 2

docker logs "$PANEL" > "$WORK/panel-before-pin.log" 2>&1

start_bridge wrong-pin

TLS_REJECTED=0

for i in $(seq 1 60); do
    docker logs "$BRIDGE" > "$WORK/wrong-pin.log" 2>&1

    if grep -Eiq \
        'RemoteCertificate|certificate.*(invalid|rejected)|SSL connection could not be established|AuthenticationException' \
        "$WORK/wrong-pin.log"; then
        TLS_REJECTED=1
        break
    fi

    if [ "$(docker inspect -f '{{.State.Running}}' "$BRIDGE")" = false ]; then
        break
    fi

    sleep 1
done

docker stop -t 5 "$BRIDGE" >/dev/null 2>&1 || true

docker logs "$BRIDGE" > "$WORK/wrong-pin.log" 2>&1
docker logs "$PANEL" > "$WORK/panel-after-pin.log" 2>&1

python3 - "$WORK" <<'CHECK'
import re
import sys
from pathlib import Path

root = Path(sys.argv[1])

def requests(name):
    lines = (root / name).read_text().splitlines()
    return [
        line for line in lines
        if re.search(
            r'READ\s+(GET|POST)|"(GET|POST)\s+/action/',
            line
        )
    ]

before = requests("panel-before-pin.log")
after = requests("panel-after-pin.log")

if before != after:
    print("[FAIL] Panel received unexpected API requests")
    for line in after[len(before):]:
        print(line)
    raise SystemExit(1)

print("[PASS] No API requests reached the panel")
CHECK

if [ "$TLS_REJECTED" -ne 1 ]; then
    echo "[FAIL] Explicit TLS rejection not confirmed"
    exit 1
fi

echo "[PASS] Explicit TLS rejection confirmed"

pass "Incorrect certificate pin rejected"

echo "[7/7] Verify isolation and clean up"
PHASE="Cleanup"

for C in "$BRIDGE" "$PANEL" "$BROKER"; do
    docker logs "$C" > "$WORK/$C.log" 2>&1
    docker rm -f "$C" >/dev/null
done

docker network rm "$NET" >/dev/null
NETWORK_CREATED=0

if docker network inspect "$NET" >/dev/null 2>&1; then
    echo "[FAIL] Test network still exists"
    exit 1
fi

pass "Test containers and network removed"
