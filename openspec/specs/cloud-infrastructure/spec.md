# cloud-infrastructure Specification

## Purpose

Defines the Azure resources that host the application, declared as code, configured so that they cannot incur
charges, and secured so that no database password exists and application secrets stay outside the repository.

## Requirements

### Requirement: Infrastructure is declared as code
All Azure resources the application needs SHALL be declared in one Bicep template in the repository, deployed to one
resource group in `centralus`. Deploying the same template and parameters again SHALL leave the resources unchanged
and SHALL keep the database's data.

#### Scenario: First deployment
- **WHEN** the template is deployed to an empty resource group
- **THEN** it creates the SQL server and database, the Container Apps environment and API app, and the Static Web App

#### Scenario: Repeated deployment
- **WHEN** the template is deployed again with the same parameters
- **THEN** no resource is replaced and no data is lost

### Requirement: Resources use only free offers
Every resource SHALL be configured to stay within a free offer. The database SHALL use the Azure SQL Database free
offer and pause, not bill, when the monthly free amount is used up. The API SHALL run on the Consumption plan with at
most one replica. The frontend SHALL use the Static Web App Free plan. The only log storage SHALL be one Log Analytics
workspace for application telemetry, with a daily ingestion cap that keeps a whole month within the free allowance
and retention within the free period. No container registry or other billed resource SHALL be created.

#### Scenario: Database free amount used up
- **WHEN** the database has used its free monthly amount
- **THEN** it pauses until the next month instead of being billed

#### Scenario: Billed resources absent
- **WHEN** the resource group is inspected after deployment
- **THEN** it contains no container registry and no resource on a paid plan
- **AND** it contains at most one Log Analytics workspace, and that workspace has a daily cap and 30-day retention

#### Scenario: Console logs not stored
- **WHEN** the resource group is inspected after deployment
- **THEN** the Container Apps environment sends its console and system logs to no destination

### Requirement: Idle application uses no resources
When nobody uses the application, the API SHALL scale to zero replicas and the database SHALL pause. Health probes
and other platform checks SHALL NOT keep the database awake.

#### Scenario: No traffic
- **WHEN** no request reaches the API for 1 hour
- **THEN** the API has zero running replicas
- **AND** the database is paused

#### Scenario: First request after idle
- **WHEN** a request arrives while the API has zero replicas and the database is paused
- **THEN** the API starts, the database resumes and the request is answered without a server error

### Requirement: API is reachable only over HTTPS
The API SHALL be exposed to the internet only through HTTPS on the platform's address. Plain HTTP requests SHALL be
redirected to HTTPS.

#### Scenario: HTTPS request
- **WHEN** a client calls the API's public HTTPS address
- **THEN** the request reaches the API

#### Scenario: HTTP request
- **WHEN** a client calls the API's public address over HTTP
- **THEN** the response redirects to HTTPS

### Requirement: Database access uses Entra identities only
The SQL server SHALL accept only Microsoft Entra authentication; SQL logins with passwords SHALL be disabled. The API
SHALL connect with its own managed identity, which may only read and write data. Changing the schema SHALL be
possible only for the deployment identity.

#### Scenario: Password login refused
- **WHEN** someone tries to connect to the database with a SQL user name and password
- **THEN** the connection is refused

#### Scenario: API reads and writes
- **WHEN** the deployed API handles a request that reads or writes tasks
- **THEN** it succeeds using its managed identity

#### Scenario: API cannot change the schema
- **WHEN** the API's identity tries to create, alter or drop a table
- **THEN** the database refuses it

### Requirement: Database network access is limited
The database SHALL accept connections only from Azure services and, during a deployment, from the deployment
runner's address. The runner's access SHALL be removed when the deployment ends, whether it succeeded or failed.

#### Scenario: After deployment
- **WHEN** a deployment has ended, successfully or not
- **THEN** the database firewall contains no rule for the runner's address

#### Scenario: Connection from the internet
- **WHEN** a client outside Azure that is not a running deployment tries to connect to the database
- **THEN** the firewall refuses the connection

### Requirement: Application secrets are supplied outside the repository
The JWT signing key and the password pepper used in Azure SHALL be stored only as encrypted secrets outside the
repository and passed to the API as secrets, never as plain settings or in logs. They SHALL stay the same across
deployments.

#### Scenario: Deployment keeps secrets
- **WHEN** the application is deployed again
- **THEN** existing sessions and passwords keep working because the signing key and pepper did not change

#### Scenario: Secret not visible
- **WHEN** the Container App's settings or the pipeline's logs are viewed
- **THEN** the signing key and pepper values are not shown

#### Scenario: Committed development secrets rejected
- **WHEN** the deployed API is given the development signing key or pepper committed in the repository
- **THEN** it fails to start, following the existing startup validation
