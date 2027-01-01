# Mizan

Mizan logs meals, workouts, and body measurements. **Today** brings those three logs together, **History** opens previous days, and **Progress** shows nutrition, bodyweight, and exercise trends. The global **Log entry** action keeps every entry over the current page, a past workout included. Training live, with a timer, templates and next weights, is the [Android app](android)'s.

Recipes, meal plans, shopping lists, trainers, households, messaging, billing, and settings live under **More**. A meal with two or more items can become a recipe, and foods and recipes share one logging picker. MCP clients and Telegram use the same backend commands and permissions as the app.

## Stack

- Next.js 16, React 19, TypeScript, Tailwind CSS, and Bun.
- Android: Kotlin and Jetpack Compose, in `android/`.
- ASP.NET Core 11, MediatR, FluentValidation, and EF Core.
- PostgreSQL 19 owns all application and identity data. Next.js has no database connection.
- Redis provides distributed caching and the SignalR backplane.
- S3-compatible storage supports MinIO and Cloudflare R2.
- Backend session cookies authenticate browsers. OAuth grants authenticate connected MCP clients and the native app.

## Run with Docker

Install Docker with Compose, then:

```sh
cp .env.example .env
```

Set `DB_PASSWORD`, `REDIS_PASSWORD`, `MCP_SERVICE_KEY`, `MCP_ADMIN_SERVICE_KEY`, `STORAGE_ACCESS_KEY_ID`, and `STORAGE_SECRET_ACCESS_KEY` to local development values. Set `PUBLIC_APP_URL=http://localhost:3000`. The two storage values are the local MinIO container's credentials. Email, storage, AI, Telegram, push and billing are set by an administrator under **Admin → Settings** ([runtime settings](docs/ADMIN.md#runtime-settings)); basic logging needs none of them.

```sh
docker compose up -d
docker compose ps
```

| Service | Development address |
| --- | --- |
| App | http://localhost:3000 |
| API and Swagger | http://localhost:5000/swagger |
| MCP | http://localhost:5001/mcp |
| PostgreSQL | localhost:5432 |
| Redis | localhost:6379 |
| MinIO console | http://localhost:9001 |

An untracked `docker-compose.override.yml` may change local ports; `docker compose ps` shows actual addresses. Development startup applies EF migrations. Production configuration lives in `docker-compose.prod.yml`; each deploy backs up the database and applies migrations before the app starts (see [migrations](docs/ARCHITECTURE.md#data-and-migrations)).

Register through the app and confirm your email. With email unset in Development, the backend prints the verification message to its console. There is no default administrator password: make your account an administrator with `dotnet run --project backend/Mizan.Api -- --create-admin you@example.com` against the same database, and open the link it prints ([first administrator](docs/ADMIN.md#first-administrator)). Verification and password links are credentials; keep them out of shared reports.

```sh
docker compose logs -f backend frontend
docker compose down
```

## Environment

The environment holds only what a process needs before it can read the database, or to find and prove itself to another service. Everything else, including Google and GitHub sign-in and the Paddle client token, is a runtime setting stored by the API ([runtime settings](docs/ADMIN.md#runtime-settings)); `ConfigurationAllowlistTests` fails when code binds another options section from configuration.

| Variable | Service | Why it stays in the environment |
| --- | --- | --- |
| `ConnectionStrings__PostgreSQL` | backend | The settings live in this database. |
| `ConnectionStrings__Redis`, `Prices__Redis` | backend, prices | Caching, the settings-changed signal and the crawl lock; read before the settings. |
| `DataProtection__KeysPath` | backend | Where the key ring that decrypts stored secrets lives. Empty keeps it in the database. |
| `Mcp__ServiceApiKey`, `Mcp__AdminServiceApiKey` | backend, MCP, Telegram, prices | How the other services prove themselves to the API before they can read settings. |
| `Mcp__TelegramServiceApiKey`, `Mcp__PricesServiceApiKey` | backend, Telegram, prices | Optional keys of their own for the bot and the prices worker. Each reaches only its service's routes; the prices key acts for nobody. Unset, `Mcp__ServiceApiKey` does their work. |
| `App__PublicUrl`, `App__CookieDomain`, `Mcp__PublicUrl`, `Mcp__AuthorizationServer`, `TelegramBot__PublicUrl` | backend, MCP, Telegram | The public origin: cookies, the OAuth issuer, the MCP resource and the webhook address, fixed per deployment. |
| `Cors__Origins__*`, `ReverseProxy__KnownProxy`, `TelegramBot__TrustedProxies` | backend, Telegram | Built into the CORS and forwarded-headers middleware at startup. |
| `API_URL`, `BACKEND_API_URL`, `TELEGRAM_BOT_URL`, `TelegramBot__ApiUrl`, `Prices__ApiUrl`, `Prices__WorkerUrl` | all | Addresses on the internal network. |
| `Outbox__Enabled`, `Mcp__Stateless` | backend, MCP | Per-instance topology: whether this instance runs background jobs, and whether MCP keeps sessions. |
| `OpenApi__Enabled`, `OTLP_ENDPOINT_URL`, `LOKI_OTLP_ENDPOINT`, `ASPNETCORE_*` | .NET services | Startup wiring: Swagger, telemetry, environment name and listen address. |
| `NEXT_PUBLIC_*`, `NEXT_SERVER_ACTIONS_ENCRYPTION_KEY` | frontend | Baked into the build (public URLs, the image host allowlist, analytics), or needed by Next.js itself. |

`Smtp__*`, `Ai__*` (including `Ai__EndUser__*`), the MCP server's `Mcp__Gateway__*`, `Storage__*`, `Push__*`, `Paddle__*`, `OAuth__*`, `Telegram__*`, `Authentication__Google__*`, `Authentication__GitHub__*` (`GOOGLE_*`, `GITHUB_*`), the frontend build's `NEXT_PUBLIC_PADDLE_ENV` and `NEXT_PUBLIC_PADDLE_CLIENT_TOKEN`, `TelegramBot__BotToken`, `TelegramBot__UseWebhook`, `TelegramBot__WebhookSecret`, `TelegramBot__MiniAppUrl` and the crawler's `Prices__UserAgent`, `Prices__RequestDelayMs` and `Prices__MaxProductsPerRun` are no longer read. Operator commands, each run once against the deployment's database:

| Command | What it does |
| --- | --- |
| `Mizan.Api --create-admin <email>` | Creates or promotes a verified administrator and prints a one-time link that sets the password ([first administrator](docs/ADMIN.md#first-administrator)). |
| `Mizan.Api --import-env-settings` | Copies the old variables above into the runtime settings, encrypting secrets, before an upgrade ([moving settings](docs/ADMIN.md#moving-settings-out-of-the-environment)). |
| `Mizan.Api --migrate` | Applies pending EF migrations and exits. |

## Run on the host

Install Bun and .NET 11. Start PostgreSQL and Redis, then configure the backend through environment variables or ignored `backend/Mizan.Api/appsettings.Development.json`:

```text
ConnectionStrings__PostgreSQL=Host=localhost;Database=mizan;Username=mizan;Password=<local password>
ConnectionStrings__Redis=localhost:6379,password=<local password>
App__PublicUrl=http://localhost:3000
```

```sh
dotnet run --project backend/Mizan.Api
```

In a separate terminal, create `frontend/.env.local` with `API_URL=http://localhost:5000` and `NEXT_PUBLIC_API_URL=http://localhost:5000`, then:

```sh
cd frontend
bun install --frozen-lockfile
bun run dev
```

Server components forward the session cookie to `API_URL`. Browser requests include credentials at `NEXT_PUBLIC_API_URL`. Production serves the app, `/api`, `/hubs`, and `/mcp` on one public origin through the reverse proxy.

## Run the Android app

Open `android/` in Android Studio, or use JDK 21 and an SDK with `platforms;android-37.1` and point `android/local.properties` at it (`sdk.dir=...`). A debug build expects the pages on `http://localhost:3000` and the API on `http://localhost:5000`, as the setups above serve them. Forward both ports to the phone or emulator:

```sh
adb reverse tcp:3000 tcp:3000
adb reverse tcp:5000 tcp:5000
cd android
./gradlew installDebug
```

`-Pmizan.debugUrl` (the backend's `App__PublicUrl`) and `-Pmizan.debugApiUrl` select other addresses. Debug builds allow plain HTTP for `localhost` and `127.0.0.1` only. A release build talks to `https://mizan.zaftech.co` (`-Pmizan.releaseUrl`, `-Pmizan.releaseApiUrl`).

- **Signing**: set `MIZAN_KEYSTORE` (a file path), `MIZAN_KEYSTORE_PASSWORD`, `MIZAN_KEY_ALIAS` and `MIZAN_KEY_PASSWORD` in the environment, then run `./gradlew bundleRelease` for the file Google Play takes. Without a keystore the build is unsigned. A published release does this in GitHub Actions and goes to internal testing ([Google Play](docs/GOOGLE_PLAY.md)).
- **Notifications**: create an Android app `com.zaftech.mizan` in Firebase and give a build four values from its `google-services.json` as `mizan.firebaseProjectId`, `mizan.firebaseSenderId`, `mizan.firebaseAppId` and `mizan.firebaseApiKey`, in `~/.gradle/gradle.properties` or with `-P`. The repository variables `MIZAN_FIREBASE_*` hold them; do not commit them. The service account key is a secret and belongs in Admin → Settings only ([settings](docs/ADMIN.md)). Without the four values, the app builds without notifications.
- **Google sign-in**: in the Google Cloud project of the web client ([settings](docs/ADMIN.md)), for `com.zaftech.mizan`, add one OAuth client of type Android for each SHA-1 of a key that signs the app: your debug key (`./gradlew signingReport`), the upload key and every key of Google Play. Google Play can sign with a chain of keys, and a phone may check the oldest one: `adb shell pm path com.zaftech.mizan` finds the installed APK, and after `adb pull`, `apksigner verify --print-certs -v base.apk` lists its keys. Use build-tools 37 or newer: older ones may not know the newest signature block and leave keys out. The app needs no value from it; it asks the API for the web client's ID. Without it, only email sign-in works, and `adb logcat -s Mizan` on the phone shows the reason Google gives.
- **Updates**: new versions reach phones through Google Play. The app shows a note when one is out, and asks on the whole screen when the release has priority 4 or 5, which only the Play Developer API can set. Google Play forbids an app to replace its own code by another route, so there is no over-the-air code update.

## Verify changes

```sh
cd frontend
bun run format:check
bun run lint
bun run typecheck
bun run test
bun run build
bunx playwright install chromium
bun run test:e2e
```

Unit tests run with `bun test` (using `frontend/bunfig.toml` with jsdom and Vitest compatibility). Playwright starts the real Next.js UI on port 3100 and a synthetic API on port 5100; with `CI` set it builds the app and serves the standalone output instead of `next dev`. It checks browser navigation, forms, persisted fixture writes, keyboard interaction, and layout. **It does not verify the .NET API, PostgreSQL, or external services.**

Set `PLAYWRIGHT_BASE_URL` and `PLAYWRIGHT_API_URL` to change ports. `PLAYWRIGHT_EXTERNAL=1` disables service startup; the suite still needs its fixture session endpoints. With the fixture services running, capture a synthetic screenshot using `bun e2e/capture.ts /today`; add `--mobile --empty` or `--dark` as needed. Reports and screenshots are Git-ignored.

Check the Android app with `./gradlew lintDebug testDebugUnitTest assembleRelease` in `android/`. Its story tests run the real screens and HTTP client on the JVM against a synthetic API.

Run backend tests separately:

```sh
docker compose --profile test run --rm test
```

The integration fixture truncates its database between tests. Use only a disposable database whose name contains `test`; `TEST_DB_CONNECTION` can select one for a host run. With no connection configured, the fixture creates a PostgreSQL Testcontainer. Never target a development or production database.

### Laws

`backend/Mizan.Tests/Domain/Oracles` states laws of the Domain rules, such as "logging every day never shortens the streak", and checks each one on thousands of generated cases with [CsCheck](https://github.com/AnthonyLloyd/CsCheck). They run with the backend tests. A failure prints the smallest failing case and a seed; set `CsCheck_Seed` to that seed to repeat it. Add a law when a rule holds for every input (totals, rounding, unit conversion, dates, matching), and compute the expected answer the simple way, not with the code under test. Use a table of cases when a person picks the answer.

After API contract changes, run the API and `bun run codegen` in `frontend` to regenerate `types/api.generated.ts`. Zod form validation is maintained separately; there is no `codegen:zod` script. CI regenerates the types from the built API's `/swagger/v1/swagger.json` and fails when the result differs from the committed file. Commit the regenerated `types/api.generated.ts` with every contract change.

## Maintain the database

Keep the EF migration history on `main` and add migrations for schema changes. Do not regenerate or reset `InitialCreate`. After entity or DbContext changes, check model agreement from `backend`:

```sh
dotnet ef migrations has-pending-model-changes --project Mizan.Infrastructure --startup-project Mizan.Api
```

An unmerged branch carries one migration. After a model change on such a branch, remove that migration and generate it again with the EF tools, from `backend`:

```sh
dotnet ef migrations remove --project Mizan.Infrastructure --startup-project Mizan.Api
dotnet ef migrations add <Name> --project Mizan.Infrastructure --startup-project Mizan.Api
```

Never edit a migration file by hand.

## Releases

Release Please opens the first release pull request for **v3.0.0**, then proposes later versions from Conventional Commits: `fix:` increments patch, `feat:` increments minor, and `!` or a `BREAKING CHANGE:` footer increments major. Keep these prefixes in commit messages or squash-merge titles. Release PRs maintain the changelog, `version.txt`, the release manifest, and the frontend package version together.

Merge a release PR to publish it. After all five images build, the workflow creates a draft release, promotes their exact digests to Docker tags `vX.Y.Z` and `X.Y.Z`, and publishes the release with deployment instructions. Existing commit and `latest` image tags continue on each eligible `main` push. If publication fails, choose **Re-run failed jobs** on that workflow run to retain the successful builds' original digests. Pending drafts resume and completed releases stay unchanged.

A manual run of the deployment workflow publishes nothing: every image waits for the tests job, which runs only on a push.

The workflow uses the existing organization secrets `RELEASE_APP_ID` and `RELEASE_APP_PRIVATE_KEY` to create a token scoped only to this repository. The GitHub App needs Contents and Pull requests write permissions, allowing release PRs to run CI. The same App can serve other repositories without sharing their versions, tags, or release PRs.

Production Compose currently follows `latest`. To pin a release, use its version tag for all five application images before running the existing deployment helper. GitHub release notes include the image digests and deployment commands.

## Documentation

- [Architecture](docs/ARCHITECTURE.md)
- [Design](DESIGN.md)
- [MCP setup, OAuth, and the Claude plugin](docs/MCP.md)
- [AI consent, limits, and administration](docs/AI.md)
- [Administration: health, mail, contact, households, runtime settings, feature flags, usage limits, and usage](docs/ADMIN.md)
- [Telegram setup](docs/TELEGRAM.md)
- [Meal planning, shopping lists, and prices](docs/PLANNING.md)
- [The Android app on Google Play](docs/GOOGLE_PLAY.md)
- [Contributor and agent guide](AGENTS.md), and [the web app's own rules](frontend/AGENTS.md)
- [Security policy](SECURITY.md)

## License

MIT.
