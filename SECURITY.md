# Security policy

## Reporting vulnerabilities

Do not report vulnerabilities in a public issue. Use GitHub's private reporting (Security > Report a vulnerability). If that option is unavailable, open an issue that only states you have a security report, without technical details; the maintainer will contact you privately.

In the report include: the `vlcom` version, a description of the problem, steps to reproduce and the impact. A confirmation reply should follow within 7 days.

## Supported versions

Development versions (`0.x`, alpha/beta): fixes go to the latest version from the `test` and `main` branches.

## Project rules

- The tool communicates with industrial controllers. By default it performs reads only.
- Writing and control require explicit flags and permission in the target configuration; an ad hoc target never writes.
- We do not store passwords, keys or tokens in code or in the repository. The local configuration (`appsettings.Local.json`) is excluded from the repository.
- The PCOM protocol has no authentication or encryption. Do not expose port 20256 to the internet; use an isolated industrial network or a VPN tunnel.
- Do not attach IP addresses, host names, serial numbers or captures from real installations to reports or issues.
