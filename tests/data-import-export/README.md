# Data Import and Export integration tests

Run from the development worktree. These tests require .NET 10 SDK and the
project's EF Core CLI, Python 3.10+, and a local SQL Server Docker container.
By default they use `nora-fintracker-sql2022` published on port 14333. Each
invocation creates its own database named `Module1Qa_<random>`. The harness
reads the local container's password privately and uses a random backup
namespace key scoped to the disposable database.

```sh
export PATH="$PATH:$HOME/.dotnet/tools"
export PYTHONDONTWRITEBYTECODE=1
dotnet build srcs/requirements/backend
dotnet ef migrations has-pending-model-changes --no-build --project srcs/requirements/backend
python3 tests/data-import-export/run.py
MODULE1_TEST_URL=http://127.0.0.1:51926 python3 tests/data-import-export/email_retry.py
MODULE1_TEST_URL=http://127.0.0.1:51928 python3 tests/data-import-export/upgrade.py
MODULE1_TEST_URL=http://127.0.0.1:51932 python3 tests/data-import-export/export_bytes.py
bash tests/data-import-export/proxy.sh
```

Set `MODULE1_SQL_CONTAINER` and `MODULE1_SQL_PORT` to match another local
container. TLS SMTP recovery uses OpenSSL and a local
fixture mail server. The Compose proxy fixture uses a cached Nginx image
with the executable and default MIME types. Override `MODULE1_NGINX_IMAGE`
if required. The fixture binds HTTPS only to loopback and demonstrates both
the default upload cap and the exact-route fix. It runs the host ASP.NET process with disposable SQL Server data.
No frontend build is required.

Capacity metrics report API wall time, EF command log count including the
worker's background commands, and sampled peak backend process RSS.
Database assertions are outside the measured interval.
