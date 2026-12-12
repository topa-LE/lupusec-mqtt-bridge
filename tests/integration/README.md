# Integration Test Infrastructure

Synthetic API responses for isolated Docker runtime tests.

## Components

- fixtures: five DTO-based API responses.
- generator: reusable C# fixture generator.
- mock-panel.py: HTTPS panel simulator.
- validate-fixtures.py: static validation.

## Validation

    python3 tests/integration/validate-fixtures.py

## Security

Use disposable certificates and synthetic credentials.
Never include production credentials or real device data.
Run the simulator on an isolated Docker network.

## Status

Fixture serialization and deserialization are tested.
Container runtime validation and populated sensor
fixtures remain pending.
