using 'main.bicep'

// Secrets come from environment variables, never from this file.
//   PowerShell:  $env:SQL_ADMIN_PASSWORD = '...'; $env:JWT_SIGNING_KEY = '...'; $env:GEMINI_API_KEY = '...'
param sqlAdminPassword = readEnvironmentVariable('SQL_ADMIN_PASSWORD')
param jwtSigningKey = readEnvironmentVariable('JWT_SIGNING_KEY')
param geminiApiKey = readEnvironmentVariable('GEMINI_API_KEY')
param alertEmail = readEnvironmentVariable('ALERT_EMAIL', '')
