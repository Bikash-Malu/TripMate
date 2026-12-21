# Azure deployment (Phase 1)

How TripMate AI runs on Azure, and how to set it up. The infrastructure is described in `infra/main.bicep`; the build and deploy pipeline is `azure-pipelines.yml`. The code is read from GitHub.

## What gets created

Every name ends in `3052003` so it is unique across Azure. Everything lives in one resource group, `tripmate-rg-3052003`.

| Resource | Name | Purpose |
|---|---|---|
| App Service plan + Web App (Linux, .NET 10) | `tripmate-plan-3052003`, `tripmate-api-3052003` | The API |
| Static Web App | `tripmate-web-3052003` | The React site |
| Azure SQL server + database | `tripmate-sql-3052003`, `tripmate-db-3052003` | The data (replaces local SQL Express) |
| Storage account + `uploads` container | `tripmatestorage3052003` | Profile photos and trip documents |
| Key Vault | `tripmate-kv-3052003` | Database connection string, JWT signing key, Gemini key |
| Log Analytics + Application Insights | `tripmate-logs-3052003`, `tripmate-insights-3052003` | Logs, traces, metrics |
| Alerts, action group, health check | `tripmate-alerts-3052003` and others | Email when the API is down, erroring or slow |
| Communication Services + Email | `tripmate-comms-3052003`, `tripmate-email-3052003` | Invitation and password-reset emails |

```
Browser -> Static Web App (site)
        -> App Service (API) -> Azure SQL
                             -> Blob Storage      (managed identity, no key)
                             -> Communication Email (managed identity, no password)
                             -> Key Vault          (secrets via Key Vault references)
                             -> Application Insights
GitHub -> Azure Pipelines -> build, test, migrate database, deploy API and site
```

The API uses its own managed identity for Blob Storage, Key Vault and email, so there is no storage key or email password anywhere. The only secrets are the database password, the JWT signing key and the Gemini key, and they live in Key Vault.

## How the app switches between local and Azure

The same code runs in both places. Azure sets app settings that turn the Azure services on:

| Setting | Effect |
|---|---|
| `Storage:BlobServiceUri` | Files go to Blob Storage instead of a folder on disk |
| `Email:Acs:Endpoint` | Email is sent through Azure Communication Services (wins over SMTP) |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | Logs and traces go to Application Insights |
| `Auth:RefreshCookieSameSite` = `None` | The sign-in cookie works across the site and API domains |
| `Cors:AllowedOrigins:0` | The site's address is allowed to call the API |

Locally none of these are set, so files stay in `App_Data`, email uses SMTP or the log, and nothing is sent to Azure.

## Before you start

- An Azure subscription where you can create resources and assign roles (Owner on the resource group is enough).
- The Azure CLI (`az`), signed in: `az login`.
- An Azure DevOps organization (free at https://dev.azure.com) and the GitHub repository.
- A Gemini API key.

## Step 1: Create the infrastructure (once, from your computer)

The Bicep file creates role assignments, which needs Owner rights, so you run it yourself and the pipeline only deploys code.

```powershell
az login
az account set --subscription "<your subscription name or id>"
az group create --name tripmate-rg-3052003 --location centralindia

# Secrets are read from environment variables, never from a file.
$env:SQL_ADMIN_PASSWORD = '<12+ characters with upper, lower, a number and a symbol>'
$env:JWT_SIGNING_KEY    = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
$env:GEMINI_API_KEY     = '<your Gemini key>'
$env:ALERT_EMAIL        = '<where alert emails should go>'   # optional

# Preview, then create.
az deployment group what-if -g tripmate-rg-3052003 -f infra/main.bicep -p infra/main.bicepparam
az deployment group create  -g tripmate-rg-3052003 -f infra/main.bicep -p infra/main.bicepparam
```

Keep the SQL password: the pipeline needs it. Keep the Gemini key private too.

It takes about 5 to 10 minutes. The output lists the API URL, the site URL and the SQL server name.

Some regions are limited for new SQL servers. If creation fails with a region error, use another with `--location` (the Static Web App has its own `staticWebAppLocation` parameter).

## Step 2: Connect GitHub and Azure DevOps

1. In Azure DevOps, create a project (for example `TripMate`).
2. **Service connection**: Project settings > Service connections > New > Azure Resource Manager > Workload identity federation (automatic). Scope it to the subscription and the resource group `tripmate-rg-3052003`. **Name it exactly `tripmate-azure`.**
3. **Environment**: Pipelines > Environments > New, named `tripmate-prod`. Optionally add **Approvals and checks** > Approvals to pause before each deploy.
4. **Variable group**: Pipelines > Library > New variable group named `tripmate-secrets` with two variables, each marked secret (the lock icon):
   - `SQL_ADMIN_PASSWORD`: the password from step 1.
   - `SWA_DEPLOYMENT_TOKEN`: from `az staticwebapp secrets list -n tripmate-web-3052003 --query properties.apiKey -o tsv`.
5. **Pipeline**: Pipelines > New pipeline > **GitHub** > choose the repository (this installs the Azure Pipelines GitHub app and asks you to sign in to GitHub) > "Existing Azure Pipelines YAML file" > `/azure-pipelines.yml` > Run. The first run asks you to permit the service connection, environment and variable group: click **Permit**.

A brand-new Azure DevOps organization has no free build minutes until Microsoft grants them. If the run says "No hosted parallelism has been purchased or granted", request the free grant at https://aka.ms/azpipelines-parallelism-request (usually approved in a day or two).

## Step 3: What happens on every push

A push or pull request to `main` runs the **Build** stage:

1. Backend: restore, build (warnings are errors), run all tests, package the API, and generate the database migration script.
2. Frontend: install, lint, type check, test, build with `VITE_API_BASE_URL` pointing at the API.

A push to `main` (not a pull request) then runs the **Deploy** stage, after your approval if you added one:

1. Applies the database migrations (the script is safe to run repeatedly).
2. Deploys the API to App Service.
3. Deploys the site to Static Web Apps.
4. Checks `/api/health` until the API answers.

The GitHub Actions workflow in `.github/workflows/ci.yml` still runs the same build and tests on GitHub, so you see a green or red mark on every commit there too.

## Step 4: Check it works

1. Open `https://tripmate-api-3052003.azurewebsites.net/api/health`. It should answer with `"status":"healthy"`.
2. Open the site address from the Bicep output (`https://<name>.azurestaticapps.net`), register, and sign in.
3. Refresh a deep page such as a trip. It should not show a 404, and you should stay signed in.
4. Upload a profile photo and a trip document, then look in the storage account's `uploads` container: the files should be there.
5. Invite someone to a trip. The email comes from `DoNotReply@<generated>.azurecomm.net`; check Spam on the first try.
6. In Application Insights, open Live Metrics and Failures to see requests and errors.

## Cost (rough, per month)

App Service B1 about 13 USD, Azure SQL S0 about 15 USD, Storage, Key Vault, Application Insights and email a few dollars together, Static Web Apps Free. About 30 to 40 USD in total. Prices change by region, so check the Azure pricing calculator.

Delete everything when you are done testing: `az group delete -n tripmate-rg-3052003`. (Key Vault keeps its name for 7 days after deletion; purge it to reuse the name sooner.)

## Troubleshooting

| Symptom | Likely cause and fix |
|---|---|
| Signed out after a refresh | `Auth__RefreshCookieSameSite` is not `None`, or the site's address is missing from `Cors__AllowedOrigins__0`. Safari and some browsers also block cross-site cookies; use your own domain for both (for example `app.` and `api.` under one domain) and set `Auth__RefreshCookieSameSite` to `Lax`. |
| An app setting shows a Key Vault error | The API's role on the vault has not propagated yet. Wait a few minutes and restart the web app. |
| Migration step fails to connect | The SQL firewall blocks the build agent. The step adds the agent's address automatically; check the service connection has Contributor on the resource group. |
| `No hosted parallelism` | The Azure DevOps free grant is pending (see step 2). |
| Uploads work but vanish | `Storage:BlobServiceUri` is not set, so files are on the web server's disk. |
| Email does not arrive | Check Spam; look for `Could not send email` in Application Insights logs; confirm the API has the "Communication and Email Service Owner" role on `tripmate-comms-3052003`. |
| First request is slow | The database or app was idle. The API warms the database on start. |

## Later

This is Phase 1. Planned additions, each independent: Front Door (one domain for the site and API, web firewall), Defender for Storage (malware scanning for uploads), scheduled reminders with Azure Functions, Redis for shared rate limits across several API instances, and SignalR for instant notifications.
