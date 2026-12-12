<p align="center">
  <img src="assets/svg/installation-header.svg" width="1012" alt="LUPUSEC MQTT Bridge - Installation and Configuration Guide">
</p>

# Installation & Configuration

> Version 1.0.1 is currently being prepared.
> Complete runtime validation before production deployment.

## Navigation

<table width="1012">
<tr>
<td width="337"><a href="#overview"><img src="assets/svg/nav-01-overview.svg" width="337" alt="Overview"></a></td>
<td width="338"><a href="#requirements"><img src="assets/svg/nav-02-requirements.svg" width="338" alt="Requirements"></a></td>
<td width="337"><a href="#installation"><img src="assets/svg/nav-03-installation.svg" width="337" alt="Installation"></a></td>
</tr>
<tr>
<td width="337"><a href="#configuration-reference"><img src="assets/svg/nav-04-configuration.svg" width="337" alt="Configuration"></a></td>
<td width="338"><a href="#certificate-pinning"><img src="assets/svg/nav-05-certificate.svg" width="338" alt="Certificate Pinning"></a></td>
<td width="337"><a href="#security"><img src="assets/svg/nav-06-security.svg" width="337" alt="Security"></a></td>
</tr>
<tr>
<td width="337"><a href="#verification"><img src="assets/svg/nav-07-verification.svg" width="337" alt="Verification"></a></td>
<td width="338"><a href="#troubleshooting"><img src="assets/svg/nav-08-troubleshooting.svg" width="338" alt="Troubleshooting"></a></td>
<td width="337"><a href="#updates-and-rollback"><img src="assets/svg/nav-09-updates.svg" width="337" alt="Updates and Rollback"></a></td>
</tr>
<tr>
<td width="337"><a href="#system-architecture"><img src="assets/svg/nav-10-architecture.svg" width="337" alt="System Architecture"></a></td>
<td width="338"><a href="#current-limitations"><img src="assets/svg/nav-11-limitations.svg" width="338" alt="Current Limitations"></a></td>
<td width="337"><a href="#credits-and-license"><img src="assets/svg/nav-12-license.svg" width="337" alt="Credits and License"></a></td>
</tr>
</table>

## Overview

LUPUSEC MQTT Bridge connects compatible LUPUSEC alarm
systems to an MQTT broker for smart home monitoring.

The project is derived from CyberDNS/Lupusec2Mqtt and
introduces security-oriented defaults, improved
configuration handling and controlled Docker deployment.

<table width="1012">
<tr><th width="261">Property</th><th width="751">Value</th></tr>
<tr><td>Target release</td><td>1.0.1</td></tr>
<tr><td>Runtime</td><td>.NET 8</td></tr>
<tr><td>Deployment</td><td>Docker Compose</td></tr>
<tr><td>Default operating mode</td><td>Read-only monitoring</td></tr>
<tr><td>Polling interval</td><td>30 seconds</td></tr>
<tr><td>License</td><td>MIT</td></tr>
</table>

The upstream project reports support for XT1 Plus,
XT2 and XT2 Plus. Compatibility may depend on the
hardware revision and firmware version.

## System Architecture

<img src="assets/svg/system-architecture.svg" width="1012" alt="System architecture and data flow">

The bridge queries the alarm panel via HTTPS and
publishes device states to an MQTT broker.

Downstream monitoring systems can consume these messages.
The diagram distinguishes the bridge data flow from
optional or planned integrations.

## Requirements

- Docker Engine and Docker Compose v2.
- Network access to the LUPUSEC panel via HTTPS.
- An accessible MQTT broker.
- Valid alarm panel credentials.
- MQTT credentials if required by the broker.
- A trusted panel certificate or verified SHA-256 pin.
- A locally built or imported Docker image.

No published container port is required for normal
monitoring.

## Installation

<img src="assets/svg/installation-workflow.svg" width="1012" alt="Docker installation workflow">

### Prepare the repository

```sh
git clone https://github.com/topa-LE/lupusec-mqtt-bridge.git
cd lupusec-mqtt-bridge
```

Use a reviewed source revision corresponding to the
intended release.

### Build the image

```sh
docker build \
  --build-arg VERSION=1.0.1 \
  --tag lupusec-mqtt-bridge:1.0.1 \
  .
```

Alternatively, import a verified release archive when
available. Verify its published checksum before import.

### Prepare local configuration

```sh
cd deploy
umask 077
cp -n options.example.json options.json
chmod 600 options.json
```

Edit `options.json` using a local editor.

Replace the example hostnames and placeholder credentials
with the actual installation settings.

For self-signed certificates, configure a verified
certificate fingerprint before starting the bridge.

### Start the container

```sh
docker compose config --quiet
docker compose up -d
```

The template uses a fixed local image version,
`pull_policy: never` and `restart: unless-stopped`.

## Configuration Reference

The local configuration file is mounted read-only at
`/data/options.json`.

See [options.example.json](../deploy/options.example.json)
and [docker-compose.yml](../deploy/docker-compose.yml).

Both nested JSON and legacy colon-delimited JSON
formats are supported.

### Panel settings

| Parameter | Description |
|---|---|
| Lupusec:Url | Required HTTPS panel URL |
| Lupusec:Login | Panel username |
| Lupusec:Password | Panel password |
| Lupusec:CertificateSha256 | Optional SHA-256 certificate fingerprint |
| Lupusec:MockMode | Development mode; false for normal operation |

### MQTT settings

| Parameter | Description |
|---|---|
| Mqtt:Server | Required broker hostname or address |
| Mqtt:Port | Broker port; default 1883 |
| Mqtt:Login | MQTT username, if required |
| Mqtt:Password | MQTT password, if required |
| Mqtt:ReadOnly | Disable MQTT control commands; default true |

### General settings

| Parameter | Default |
|---|---|
| PollFrequencyInSeconds | 30 |
| DiagnosticsEnabled | false |
| Serilog:MinimumLevel:Default | Information |

The startup validator checks required settings,
the panel URL, the configured MQTT port and the
polling interval.

Use a reasonable polling interval for the alarm panel.

### Supported JSON formats

Nested JSON:

```json
{
  "Lupusec": {
    "Url": "https://panel.example.invalid"
  },
  "Mqtt": {
    "ReadOnly": true
  }
}
```

Legacy flat JSON:

```json
{
  "Lupusec:Url": "https://panel.example.invalid",
  "Mqtt:ReadOnly": true
}
```

These are partial examples. Use the complete
configuration template for actual installations.

## Certificate Pinning

Standard HTTPS certificate validation is used when
no fingerprint is configured.

Self-signed certificates can be accepted by explicitly
configuring a verified SHA-256 fingerprint.

Inspect the panel certificate:

```sh
PANEL_HOST="panel.example.invalid"

openssl s_client \
  -connect "${PANEL_HOST}:443" \
  -servername "$PANEL_HOST" \
  </dev/null 2>/dev/null |
openssl x509 \
  -noout \
  -subject \
  -issuer \
  -dates \
  -fingerprint \
  -sha256
```

Replace the example hostname with the actual panel
hostname or address.

Verify the fingerprint through a trusted independent
source or trusted local connection before accepting it.
Retrieving a certificate over the network alone does
not establish its authenticity.

Set the verified fingerprint in
`Lupusec:CertificateSha256`.

Both colon-separated and continuous hexadecimal
fingerprints are accepted.

Certificate pinning checks the configured HTTPS host,
port, certificate validity period and SHA-256 hash.

HTTP redirects are disabled for panel requests.

When the panel certificate changes, verify the new
certificate before updating the configured fingerprint.

Never disable certificate verification globally.

## Security

<img src="assets/svg/security-architecture.svg" width="1012" alt="Security architecture">

### Read-only monitoring

Keep `Mqtt:ReadOnly` set to `true` for monitoring-only
installations.

The bridge does not register MQTT command subscriptions
or advertise MQTT command topics in this mode.

This is an application-level restriction. It does not
replace MQTT broker access control or panel permissions.

Use dedicated credentials and restrictive broker ACLs
where supported.

### Diagnostics

Keep `DiagnosticsEnabled` set to `false`.

When disabled, the diagnostic download endpoint returns
HTTP 404.

Enabling diagnostics exposes an unauthenticated endpoint
that may contain sensitive panel and device information.
Do not expose it publicly.

### Credential protection

- Store real credentials only in local configuration.
- Restrict access to `options.json`.
- Never commit credentials, private keys or backups.
- Keep the configuration mount read-only.
- Do not publish unnecessary container ports.

Repository Git ignore rules exclude local deployment
configuration and secret files.

Git ignore rules do not protect files that are already
tracked or deliberately force-added.

The standard MQTT port 1883 does not provide transport
encryption. Use a trusted, restricted network.
MQTT TLS support is not established by this release.

## Verification

<img src="assets/svg/release-quality.svg" width="1012" alt="Verified source regression test results">

The source regression tests passed with 38 successful
tests and zero C# compiler warnings.

Final Docker runtime validation remains pending.

Inspect the running container:

```sh
docker compose ps
docker compose logs --tail=100 lupusec-mqtt-bridge
```

Check startup, panel communication, MQTT connectivity
and read-only mode.

Use an authorized MQTT subscriber to verify that the
expected device states are published.

A running container alone does not establish that
device data is current or complete.

Do not activate alarm controls merely to test monitoring.

## Troubleshooting

| Symptom | Recommended action |
|---|---|
| Missing configuration file | Check the bind mount and options.json |
| Invalid configuration | Correct the named configuration parameter |
| Certificate validation failure | Verify certificate validity and fingerprint |
| HTTP 401 | Verify panel credentials and permissions |
| MQTT connection failure | Check broker address, port and credentials |
| Missing device states | Inspect panel communication and MQTT messages |
| Repeated container exits | Stop the container and inspect its logs |

Do not publish unredacted logs or diagnostic archives.

## Updates and Rollback

Use explicit image versions and controlled updates.

Before updating:

- Back up the Compose file and local configuration.
- Preserve the currently working Docker image.
- Review release notes and configuration changes.
- Verify the new release archive or build source.

Update the image tag only after the new image is
available locally.

Recreate the service and verify actual MQTT device data.

If the update fails, restore the previous Compose
configuration and options file, select the previous
image tag and recreate the service.

Avoid automatic image updates for alarm monitoring.

## Current Limitations

- Monitoring heartbeat and stale-data detection remain
  planned improvements.
- Full Home Assistant discovery compatibility in
  read-only mode has not been established.
- Hardware and firmware compatibility must be verified
  for each installation.
- Release 1.0.1 requires final Docker runtime validation
  and deployment approval.

The bridge is a supplementary monitoring integration,
not a replacement for the alarm system itself.

## Credits and License

<table width="1012">
<tr>
<td width="506" align="center">
<a href="https://github.com/CyberDNS/Lupusec2Mqtt/blob/master/LICENSE"><img src="assets/svg/footer-original.svg" width="506" alt="Original project and MIT license - David Ney"/></a>
</td>
<td width="506" align="center">
<a href="../LICENSE"><img src="assets/svg/footer-license.svg" width="506" alt="LUPUSEC MQTT Bridge MIT license"/></a>
</td>
</tr>
<tr>
<td colspan="2" align="center">
<img src="assets/svg/footer-closing.svg" width="1012" alt="Developed with love by topa-LE - Version 1.0.1"/>
</td>
</tr>
<tr>
<td colspan="2" align="left">
<a href="#navigation">↑ Back to navigation</a>
</td>
</tr>
</table>

## Release 1.0.1 Validation

| Validation | Result |
|---|---|
| Unit tests | 38/38 passed |
| Isolated integration phases | 7/7 passed |
| Final release validation | 6/6 passed |
| Compiler warnings | 0 |
| Nested and flat JSON configuration | Passed |
| Certificate pin rejection | Passed |
| Read-only MQTT operation | Passed |
| Disabled diagnostics endpoint | Passed |
| Production validation | Pending |
| GitHub publication | Pending |

The integration environment uses a simulated HTTPS alarm panel
and an isolated MQTT broker. Real hardware validation of release
1.0.1 remains pending.

The panel API uses GET for token retrieval and POST for read
operations. Read-only mode disables MQTT command subscriptions;
it does not prohibit HTTP POST requests used to retrieve panel data.

Heartbeat monitoring, extended outage recovery tests and prevention
of overlapping polling cycles remain planned improvements.

See the [main README](../README.md) for the project overview.
