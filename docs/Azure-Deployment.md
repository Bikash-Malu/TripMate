# Azure deployment (Phase 1)

How TripMate AI runs on Azure, and how to set it up. The infrastructure is described in `infra/main.bicep`; the build and deploy pipeline is `.github/workflows/deploy.yml` (with `azure-pipelines.yml` as an alternative). The code is read from GitHub.

## What gets created

Every name ends in `3052003` so it is unique across Azure. Everything lives in one resource group, `tripmate-rg-3052003`.

| Resource | Name | Purpose |
|---|---|---|
| App Service plan + Web App (Linux, .NET 10) | `tripmate-plan-3052003`, `tripmate-api-3052003` | The API |
| Static Web App | `tripmate-web-3052003` | The React site |
| Azure SQL server + database | `tripmate-sql-3052003`, `tripmate-db-3052003` | The data (replaces local SQL Express) |
| Storage account + `uploads` container | `tripmatestorage3052003` | Profile photos and trip documents |
| Key Vault | `tripmate-kv-3052003` | Database connection string, JWT signing key, Gemini key |
| Function App (timer, same plan) | `tripmate-func-3052003` | Every day at 06:00 emails people who have not answered a trip invitation (see below) |
| Service Bus (Basic), queue `email` | `tripmate-bus-3052003` | Emails wait here until a function sends them, with retries (see below) |
| Log Analytics + Application Insights | `tripmate-logs-3052003`, `tripmate-insights-3052003` | Logs, traces, metrics |
| Alerts, action group, health check | `tripmate-alerts-3052003` and others | Email when the API is down, erroring or slow |

```
Browser -> Static Web App (site)
        -> App Service (API) -> Azure SQL
                             -> Blob Storage      (managed identity, no key)
                             -> Service Bus queue "email" ........ invitation and reset emails
                                  -> Function App (SendEmail) -> SMTP server (e.g. Gmail)
                             -> Key Vault          (secrets via Key Vault references)
                             -> Application Insights
GitHub (push to main) -> GitHub Actions -> build, test, migrate database, deploy API and site
```

The API uses its own managed identity for Blob Storage and Key Vault, so there is no storage key anywhere. The secrets are the database password, the JWT signing key, the Gemini key and the SMTP password, and they live in Key Vault. Email goes out over ordinary SMTP (Gmail by default), the same way it does on your computer; in Azure the API queues each email and the `SendEmail` function sends it (see "Email queue" below).

## How the app switches between local and Azure

The same code runs in both places. Azure sets app settings that turn the Azure services on:

| Setting | Effect |
|---|---|
| `Storage:BlobServiceUri` | Files go to Blob Storage instead of a folder on disk |
| `Email:Smtp:Host`, `Username`, `Password` | Invitation and reset emails are sent over SMTP (the password is a Key Vault reference) |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | Logs and traces go to Application Insights |
| `Auth:RefreshCookieSameSite` = `None` | The sign-in cookie works across the site and API domains |
| `Cors:AllowedOrigins:0` | The site's address is allowed to call the API |

Locally none of these are set, so files stay in `App_Data`, email uses SMTP or the log, and nothing is sent to Azure.

## Before you start

- An Azure subscription where you can create resources and assign roles (Owner on the resource group is enough).
- The Azure CLI (`az`), signed in: `az login`.
- The code in a GitHub repository.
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

# Email over SMTP (optional; without it no email is sent). For Gmail use an App Password, never the account password.
$env:SMTP_USERNAME      = 'you@gmail.com'
$env:SMTP_PASSWORD      = '<16-character app password>'

# Preview, then create.
az deployment group what-if -g tripmate-rg-3052003 -f infra/main.bicep -p infra/main.bicepparam
az deployment group create  -g tripmate-rg-3052003 -f infra/main.bicep -p infra/main.bicepparam
```

Keep the SQL password: the pipeline needs it. Keep the Gemini key private too.

It takes about 5 to 10 minutes. The output lists the API URL, the site URL and the SQL server name.

Some regions are limited for new SQL servers. If creation fails with a region error, use another with `--location` (the Static Web App has its own `staticWebAppLocation` parameter).

## Step 2: Let GitHub deploy to Azure (once)

GitHub Actions signs in to Azure with OIDC (a short-lived token), so no Azure password is stored in GitHub. The workflow is `.github/workflows/deploy.yml`. It reads the database password from Key Vault and the site token from Azure at run time, so GitHub only needs three identifiers.

**2a. Create the sign-in identity in Azure** (already done for this project; repeat only for a new environment):

```powershell
$rg = 'tripmate-rg-3052003'
$appId = az ad app create --display-name tripmate-github-deploy --query appId -o tsv
$spId  = az ad sp create --id $appId --query id -o tsv
@{ name='github-production'; issuer='https://token.actions.githubusercontent.com'
   subject='repo:<github-user>/<repo>:environment:production'; audiences=@('api://AzureADTokenExchange') } |
  ConvertTo-Json | Set-Content fed.json -Encoding ascii
az ad app federated-credential create --id $appId --parameters fed.json
$sub = az account show --query id -o tsv
az role assignment create --assignee-object-id $spId --assignee-principal-type ServicePrincipal --role Contributor --scope "/subscriptions/$sub/resourceGroups/$rg"
az role assignment create --assignee-object-id $spId --assignee-principal-type ServicePrincipal --role "Key Vault Secrets User" --scope (az keyvault show -n tripmate-kv-3052003 -g $rg --query id -o tsv)
```

**2b. Add three repository secrets in GitHub** (Settings > Secrets and variables > Actions > New repository secret). Find the values with:

```powershell
az ad app list --display-name tripmate-github-deploy --query "[0].appId" -o tsv   # AZURE_CLIENT_ID
az account show --query tenantId -o tsv                                            # AZURE_TENANT_ID
az account show --query id -o tsv                                                  # AZURE_SUBSCRIPTION_ID
```

**2c. Optional approval gate.** Settings > Environments > `production` > Required reviewers. The deploy job then waits for you to approve each release.

## Step 3: What happens on every push

A push to `main` runs the **Deploy to Azure** workflow:

1. **Build and test**: backend build (warnings are errors) and tests, frontend lint, type check, tests and build (pointed at the API address), the API package, and the database migration script.
2. **Deploy** (after your approval, if you added one):
   1. Opens a temporary database firewall rule for the runner, then closes it again.
   2. Applies the database migrations (safe to run repeatedly).
   3. Deploys the API to App Service.
   4. Deploys the site to Static Web Apps.
   5. Checks `/api/health` until the API answers.

You can also run it by hand from the Actions tab (**Deploy to Azure > Run workflow**). The separate **CI** workflow still checks every pull request.

### Alternative: Azure Pipelines

`azure-pipelines.yml` does the same job with Azure DevOps. It is set to manual so it never deploys at the same time as GitHub. To use it instead: turn off `deploy.yml`, change `trigger` and `pr` in the file to `main`, create a service connection named `tripmate-azure`, an environment `tripmate-prod`, and a variable group `tripmate-secrets` with secrets `SQL_ADMIN_PASSWORD` (from user-secrets key `Azure:SqlAdminPassword`) and `SWA_DEPLOYMENT_TOKEN` (`az staticwebapp secrets list -n tripmate-web-3052003 --query properties.apiKey -o tsv`). A new Azure DevOps organization has no free build minutes until Microsoft grants them (https://aka.ms/azpipelines-parallelism-request).

## Step 4: Check it works

1. Open `https://tripmate-api-3052003.azurewebsites.net/api/health`. It should answer with `"status":"healthy"`.
2. Open the site address from the Bicep output (`https://<name>.azurestaticapps.net`), register, and sign in.
3. Refresh a deep page such as a trip. It should not show a 404, and you should stay signed in.
4. Upload a profile photo and a trip document, then look in the storage account's `uploads` container: the files should be there.
5. Invite someone to a trip. The email comes from your SMTP address; check Spam on the first try.
6. In Application Insights, open Live Metrics and Failures to see requests and errors.

## Daily invitation reminder (timer function)

`backend/src/TripMateAI.Functions` is an Azure Functions app (.NET 10, isolated worker) with one timer function, `InvitationReminder`. It reuses the Application and Infrastructure layers, so it reads the same database and sends through the same SMTP settings as the API.

- **When:** every day at 06:00 in the time zone `reminderTimeZone` (default `Asia/Kolkata`, set as `WEBSITE_TIME_ZONE`). Change the time with the `reminderSchedule` Bicep parameter (NCRONTAB: `second minute hour day month weekday`) or edit the `ReminderSchedule` app setting, no redeploy needed.
- **Who:** every address with a pending, unexpired invitation gets one email listing all trips waiting for an answer. Accepted, declined, withdrawn and expired invitations are skipped, so the reminders stop by themselves (an invitation lives 7 days).
- **Link:** the emailed accept token is stored only as a hash, so a reminder cannot repeat it. It links to `{Frontend:BaseUrl}/notifications`, where the signed-in invitee accepts or declines.
- **Safety:** it never runs on start-up or deploy (`RunOnStartup = false`); one failed address does not stop the others. It runs on the existing App Service plan, so it adds no cost, and it uses its own managed identity for Key Vault and the storage account (no keys).
- **Check:** Function App > Functions > InvitationReminder > Monitor, or in Application Insights search for "Invitation reminder run". To test now, Function App > Functions > InvitationReminder > Code + Test > Test/Run (this sends real emails to people with open invitations).

## Email queue (Service Bus)

Without the queue the API sends each email itself, while the person waits, and a Gmail hiccup loses the email. With it, the API drops the email on a queue and answers at once; the `SendEmail` function (in `TripMateAI.Functions`) picks it up and sends it over SMTP.

- **Retries:** a failed send is tried again by Service Bus, 5 times in all, then moved to the **dead-letter queue** instead of being lost. A message that is not a complete email, or has a malformed address, goes to the dead-letter queue at once (retrying cannot fix it).
- **Alert:** `tripmate-email-deadletter-alert-3052003` goes to the action group when anything reaches the dead-letter queue. To look at it: Service Bus namespace > Queues > email > Service Bus Explorer > Dead-letter.
- **Expiry:** an email not delivered after one day is dropped to the dead-letter queue as well; an old invitation reminder is no use.
- **No keys:** the namespace has local (key) authentication turned off. The API's identity is **Azure Service Bus Data Sender** and the function's is **Data Receiver**, both only on the `email` queue.
- **The switch:** the API setting `ServiceBus__FullyQualifiedNamespace` turns queuing on. Delete it and the API sends directly again (nothing else changes). The function has a different setting, `ServiceBusConnection__fullyQualifiedNamespace`, on purpose: the function always sends over SMTP itself and can never queue its own mail in a loop.
- **Locally:** with no Service Bus setting nothing changes: SMTP if configured, otherwise the message is only logged.
- **What changes for users:** the API now answers before the email is sent, so a failed delivery shows up later (dead-letter alert), not as an error on the invitation request. The queue holds the invitation link until it is sent; only the two identities above can read it.
- **Rollout:** run the Bicep step first (it creates the namespace, queue, roles and settings), then push the code. If the new API is live before the new function, emails simply wait in the queue until the function is published (up to a day).

## Cost (rough, per month)

App Service B1 about 13 USD, Azure SQL S0 about 15 USD, Service Bus Basic a few cents, Storage, Key Vault and Application Insights a few dollars together, Static Web Apps Free. About 30 to 40 USD in total. Prices change by region, so check the Azure pricing calculator.

Delete everything when you are done testing: `az group delete -n tripmate-rg-3052003`. (Key Vault keeps its name for 7 days after deletion; purge it to reuse the name sooner.)

## Troubleshooting

| Symptom | Likely cause and fix |
|---|---|
| Signed out after a refresh | `Auth__RefreshCookieSameSite` is not `None`, or the site's address is missing from `Cors__AllowedOrigins__0`. Safari and some browsers also block cross-site cookies; use your own domain for both (for example `app.` and `api.` under one domain) and set `Auth__RefreshCookieSameSite` to `Lax`. |
| An app setting shows a Key Vault error | The API's role on the vault has not propagated yet. Wait a few minutes and restart the web app. |
| Migration step fails to connect | The SQL firewall blocks the build agent. The workflow opens a temporary rule for the runner; check the sign-in identity has Contributor on the resource group. |
| The deploy job cannot sign in to Azure | The three secrets are missing or wrong, or the federated credential subject does not match the repository and the `production` environment. |
| Uploads work but vanish | `Storage:BlobServiceUri` is not set, so files are on the web server's disk. |
| Email does not arrive | Check Spam; look for `Could not send email` in Application Insights logs; confirm `Email__Smtp__Host`, `Username` and `Password` are set on the web app and the password is a Gmail App Password (not the account password). |
| First request is slow | The database or app was idle. The API warms the database on start. |

## Later

This is Phase 1. Planned additions, each independent: Front Door (one domain for the site and API, web firewall), Defender for Storage (malware scanning for uploads), scheduled reminders with Azure Functions, Redis for shared rate limits across several API instances, and SignalR for instant notifications.
