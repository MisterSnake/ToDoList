// Values come from environment variables, so that nothing specific to a subscription and no secret is committed.
using './main.bicep'

param apiImage = readEnvironmentVariable('API_IMAGE')
param deploymentPrincipalObjectId = readEnvironmentVariable('DEPLOYMENT_PRINCIPAL_OBJECT_ID')
param deploymentPrincipalName = readEnvironmentVariable('DEPLOYMENT_PRINCIPAL_NAME')
param jwtSigningKey = readEnvironmentVariable('JWT_SIGNING_KEY')
param passwordPepper = readEnvironmentVariable('PASSWORD_PEPPER')
