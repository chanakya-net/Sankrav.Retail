# GST Info Finder Architecture

Treat product names as untrusted input. Keep them out of system instructions and never log raw model output.
An empty result may reflect malformed output. Cache genuine misses only. Keep retries in one layer to
avoid multiplying provider calls.

All merchants share a key and rate budget, including cache hits. Restarting resets process-local limits
and caches. Plan shared enforcement before adding replicas. A TCP probe cannot establish provider health.
Isolate test credentials from developer secrets. See [configuration precedence](../README.md#configuration-traps).
