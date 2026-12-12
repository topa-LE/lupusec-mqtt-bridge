<img src="docs/assets/readme/header.svg" width="837" alt="LUPUSEC MQTT Bridge">

A Docker-based MQTT bridge for LUPUSEC alarm systems, focused on secure monitoring, read-only operation and smart home integration.

## Navigation

<table width="837">
  <tr>
    <td width="279"><a href="#overview"><img src="docs/assets/readme/nav-01.svg" width="279" alt="Overview"></a></td>
    <td width="279"><a href="#architecture"><img src="docs/assets/readme/nav-02.svg" width="279" alt="Architecture"></a></td>
    <td width="279"><a href="#security"><img src="docs/assets/readme/nav-03.svg" width="279" alt="Security"></a></td>
  </tr>
  <tr>
    <td width="279"><a href="#installation"><img src="docs/assets/readme/nav-04.svg" width="279" alt="Installation"></a></td>
    <td width="279"><a href="#configuration"><img src="docs/assets/readme/nav-05.svg" width="279" alt="Configuration"></a></td>
    <td width="279"><a href="#compatibility"><img src="docs/assets/readme/nav-06.svg" width="279" alt="Compatibility"></a></td>
  </tr>
  <tr>
    <td width="279"><a href="#mqtt-integration"><img src="docs/assets/readme/nav-07.svg" width="279" alt="MQTT Integration"></a></td>
    <td width="279"><a href="#testing"><img src="docs/assets/readme/nav-08.svg" width="279" alt="Testing"></a></td>
    <td width="279"><a href="#releases"><img src="docs/assets/readme/nav-09.svg" width="279" alt="Releases"></a></td>
  </tr>
  <tr>
    <td width="279"><a href="#documentation"><img src="docs/assets/readme/nav-10.svg" width="279" alt="Documentation"></a></td>
    <td width="279"><a href="#roadmap"><img src="docs/assets/readme/nav-11.svg" width="279" alt="Roadmap"></a></td>
    <td width="279"><a href="#credits--license"><img src="docs/assets/readme/nav-12.svg" width="279" alt="Credits &amp; License"></a></td>
  </tr>
</table>

## Overview

LUPUSEC MQTT Bridge is an independent fork of CyberDNS/Lupusec2Mqtt. It extends the upstream project with security improvements, configuration validation and reusable deployment and integration test infrastructure.

## Architecture

<img src="docs/assets/readme/architecture.svg" width="837" alt="System architecture">

The bridge reads alarm panel data and publishes MQTT discovery and state messages. Downstream monitoring integrations are separate components.

See the [installation guide](docs/INSTALLATION.md) for detailed architecture diagrams.

## Security

- Read-only MQTT operation enabled by default.
- Optional SHA-256 certificate pinning.
- Standard certificate validation when no pin is configured.
- HTTP redirects disabled.
- Diagnostics endpoint disabled by default.
- Sanitized application HTTP logging.
- Snapshot validation before cache updates.

Read-only mode is an application-level restriction, not a replacement for broker ACLs. MQTT transport encryption is not established by the default deployment. Diagnostics must not be exposed to untrusted networks.

## Installation

Clone the repository and build the local image:

```bash
git clone https://github.com/topa-LE/lupusec-mqtt-bridge.git
cd lupusec-mqtt-bridge
docker build --build-arg VERSION=1.0.1 -t lupusec-mqtt-bridge:1.0.1 .
```

Prepare the deployment configuration:

```bash
cd deploy
umask 077
cp -n options.example.json options.json
chmod 600 options.json
```

Edit `options.json` with the panel address, certificate fingerprint and local credentials before starting the bridge.

```bash
docker compose config --quiet
docker compose up -d
docker compose ps
docker compose logs --tail=100
```

For prerequisites and certificate verification, read the [complete installation guide](docs/INSTALLATION.md).

## Configuration

Both nested JSON and flat colon-delimited JSON are supported.

<table width="837">
<tr><th width="261">Setting</th><th width="576">Default or purpose</th></tr>
<tr><td><code>Lupusec:Url</code></td><td>HTTPS panel address</td></tr>
<tr><td><code>Lupusec:CertificateSha256</code></td><td>Optional certificate fingerprint</td></tr>
<tr><td><code>Mqtt:Server</code></td><td>MQTT broker address</td></tr>
<tr><td><code>Mqtt:ReadOnly</code></td><td><code>true</code></td></tr>
<tr><td><code>PollFrequencyInSeconds</code></td><td><code>30</code></td></tr>
<tr><td><code>DiagnosticsEnabled</code></td><td><code>false</code></td></tr>
</table>

See the [example configuration](deploy/options.example.json) for additional settings. Never commit actual credentials.

## Compatibility

The upstream project reports support for:

- LUPUSEC XT1 Plus
- LUPUSEC XT2
- LUPUSEC XT2 Plus

The fork has been tested using an isolated HTTPS panel simulator and MQTT broker. Full hardware compatibility is not independently certified.

## MQTT Integration

The bridge publishes retained discovery and state messages using the upstream MQTT topic structure.

Example state topics:

```text
homeassistant/alarm_control_panel/lupusec/lupusec_alarm_area1/state
homeassistant/alarm_control_panel/lupusec/lupusec_alarm_area2/state
```

Read-only mode disables MQTT command subscriptions. Compatibility with every Home Assistant discovery entity in read-only mode has not yet been verified.

## Testing

<img src="docs/assets/readme/release-quality.svg" width="837" alt="Release validation results">

Release 1.0.1 passed 38 unit tests and seven isolated integration test phases.

The integration tests verify both configuration formats, MQTT publications, disabled command subscriptions, disabled diagnostics and rejection of an incorrect certificate fingerprint.

```bash
dotnet test src/Lupusec2Mqtt.Tests/Lupusec2Mqtt.Tests.csproj
bash tests/integration/run-tests.sh lupusec-mqtt-bridge:1.0.1
```

See [integration test documentation](tests/integration/README.md).

## Releases

<table width="837">
<tr><th width="160">Version</th><th width="457">Description</th><th width="220">Status</th></tr>
<tr><td>1.0.1</td><td>Configuration and security improvements</td><td>Locally validated</td></tr>
<tr><td>1.0.0</td><td>Initial security-enhanced release</td><td>Previous version</td></tr>
</table>

Version 1.0.1 adds improved JSON configuration loading, startup validation, sanitized HTTP logging, snapshot validation and initial snapshot retry handling.

Production validation and GitHub release publication are pending.

## Documentation

<table width="837">
<tr>
<td width="209" align="center">
<a href="docs/INSTALLATION.md"><img src="docs/assets/readme/doc-01.svg" width="209" alt="Installation and configuration"/></a>
</td>
<td width="209" align="center">
<a href="deploy/docker-compose.yml"><img src="docs/assets/readme/doc-02.svg" width="209" alt="Docker Compose template"/></a>
</td>
<td width="209" align="center">
<a href="deploy/options.example.json"><img src="docs/assets/readme/doc-03.svg" width="209" alt="Example configuration"/></a>
</td>
<td width="210" align="center">
<a href="tests/integration/README.md"><img src="docs/assets/readme/doc-04.svg" width="210" alt="Integration test infrastructure"/></a>
</td>
</tr>
</table>

## Roadmap

- [ ] Production validation of version 1.0.1
- [ ] Connection recovery and failure-path integration tests
- [ ] Heartbeat and data freshness monitoring
- [ ] Prevention of overlapping polling cycles
- [ ] InfluxDB and Grafana integration
- [ ] TP7 Homelab Control Center integration

## Credits & License

<table width="837">
<tr>
<td width="418" align="center">
<a href="https://github.com/CyberDNS/Lupusec2Mqtt/blob/master/LICENSE"><img src="docs/assets/readme/footer-original.svg" width="418" alt="Original project and MIT license - David Ney"/></a>
</td>
<td width="419" align="center">
<a href="LICENSE"><img src="docs/assets/readme/footer-license.svg" width="419" alt="LUPUSEC MQTT Bridge MIT license"/></a>
</td>
</tr>
<tr>
<td colspan="2" align="center">
<img src="docs/assets/readme/footer-closing.svg" width="837" alt="Developed with love by topa-LE - Version 1.0.1"/>
</td>
</tr>
<tr>
<td colspan="2" align="left">
<a href="#navigation">↑ Back to navigation</a>
</td>
</tr>
</table>
