# HTTPS

The app redirects HTTP to HTTPS and sends HSTS outside Development. It sets secure cookies only over HTTPS, so run it over HTTPS everywhere real people sign in.

* **IIS**: bind a certificate in *Bindings*. Use a CA certificate (for example from Let's Encrypt with win-acme).
* **Behind a reverse proxy (nginx, Caddy, a load balancer)**: the app does not yet read `X-Forwarded-Proto`, so a proxy that talks plain HTTP to the app
  will cause redirect loops. Either let the proxy pass HTTPS through to the app, or add `UseForwardedHeaders` before `UseHttpsRedirection`
  (listed in `Documentation/UNRESOLVED.md`).
* **Docker**: the container listens on plain HTTP port 8080; terminate TLS in front of it and see the point above.
