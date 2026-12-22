using 'main.bicep'

// Secrets come from environment variables, never from this file.
//   PowerShell:  $env:SQL_ADMIN_PASSWORD = '...'; $env:JWT_SIGNING_KEY = '...'; $env:GEMINI_API_KEY = '...'
param sqlAdminPassword = readEnvironmentVariable('SQL_ADMIN_PASSWORD')
param jwtSigningKey = readEnvironmentVariable('JWT_SIGNING_KEY')
param geminiApiKey = readEnvironmentVariable('GEMINI_API_KEY')
param alertEmail = readEnvironmentVariable('ALERT_EMAIL', '')

// Email over SMTP (optional). For Gmail use an App Password, never the account password.
//   $env:SMTP_USERNAME = 'you@gmail.com'; $env:SMTP_PASSWORD = '<16-character app password>'
param smtpUsername = readEnvironmentVariable('SMTP_USERNAME', '')
param smtpFromAddress = readEnvironmentVariable('SMTP_FROM_ADDRESS', '')
param smtpPassword = readEnvironmentVariable('SMTP_PASSWORD', '')
