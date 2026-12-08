# Security

This is research software for use on your own computer.

- The only network connection is the optional bridge between Unity and MATLAB. The server binds to `127.0.0.1` and cannot be reached from other machines. It has no authentication and no encryption, so do not forward its port or change the address to a public one.
- Messages are parsed as JSON data. Nothing that arrives over the bridge is executed.
- The project needs no account, key or password, and it collects no usage data of its own.
- In the editor, exports and recordings are written to `unity/Exports`, which is not under version control. The Windows program writes them to its own data folder (`%USERPROFILE%\AppData\LocalLow\RIS\RIS Drone`). Nothing is uploaded.

To report a vulnerability, please use "Report a vulnerability" in the Security tab of the repository instead of a public issue.
