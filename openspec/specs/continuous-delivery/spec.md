# continuous-delivery Specification

## Purpose

Makes every change to the repository tested automatically and makes the `main` branch deploy itself to Azure only
after its tests pass, without storing Azure credentials in GitHub.

## Requirements

### Requirement: Every change is tested
Every pull request to `main` and every push to any branch SHALL run the backend unit tests, the backend integration
tests against a real SQL Server database, the frontend tests and a production build of the frontend. The run SHALL
fail if any of them fails.

#### Scenario: Pull request with a failing test
- **WHEN** a pull request contains a change that makes a backend integration test fail
- **THEN** the run for that pull request fails
- **AND** it shows which test failed

#### Scenario: Frontend build broken
- **WHEN** a push contains a change that breaks the frontend production build
- **THEN** the run fails

#### Scenario: All checks pass
- **WHEN** all tests and the frontend build pass
- **THEN** the run succeeds

### Requirement: Combined coverage report is published
Each run SHALL produce one backend coverage report that combines the unit and integration tests and SHALL make it
available to download from the run, and show its summary in the run's summary page.

#### Scenario: Coverage available
- **WHEN** a run has finished the backend tests
- **THEN** the run offers the combined coverage report for download
- **AND** the run's summary shows the line and branch coverage totals

### Requirement: Only main is deployed, and only after tests pass
The pipeline SHALL deploy only for pushes to `main` and only after every check in the same run has passed. Pull
requests and other branches SHALL never deploy or sign in to Azure. Two deployments SHALL NOT run at the same time.

#### Scenario: Push to main with passing tests
- **WHEN** a commit is pushed to `main` and all checks pass
- **THEN** the pipeline deploys that commit

#### Scenario: Push to main with failing tests
- **WHEN** a commit is pushed to `main` and a check fails
- **THEN** nothing is deployed and the running application is unchanged

#### Scenario: Pull request
- **WHEN** a pull request runs
- **THEN** no deployment step runs and no Azure sign-in is attempted

#### Scenario: Two pushes in quick succession
- **WHEN** a second commit is pushed to `main` while the first one is deploying
- **THEN** the second deployment starts only after the first has finished

### Requirement: Deployment order keeps the application consistent
A deployment SHALL apply the infrastructure first, then the database migrations, then the new API version, then the
frontend. If a step fails, the later steps SHALL NOT run. The deployed API image SHALL be identified by the commit it
was built from.

#### Scenario: Migration fails
- **WHEN** the database migration step fails
- **THEN** the API and frontend are not updated
- **AND** the run fails

#### Scenario: API version traceable
- **WHEN** a deployment has finished
- **THEN** the running API's image tag is the commit SHA that was deployed

#### Scenario: Frontend points at the deployed API
- **WHEN** the frontend is deployed
- **THEN** its configuration file contains the deployed API's HTTPS address

### Requirement: Deployed application is checked after deployment
After deploying, the pipeline SHALL call the deployed API's health endpoint, allowing enough time for the API and
database to wake up, and SHALL fail the run if it does not report `Healthy`.

#### Scenario: Healthy after deploy
- **WHEN** the health endpoint reports `Healthy` within the allowed time
- **THEN** the run succeeds

#### Scenario: Unhealthy after deploy
- **WHEN** the health endpoint does not report `Healthy` within the allowed time
- **THEN** the run fails

### Requirement: No long-lived Azure credentials in GitHub
The pipeline SHALL sign in to Azure with short-lived tokens issued for this repository's `main` branch (OpenID
Connect federation). No Azure password, client secret or database password SHALL be stored as a GitHub secret or in
the repository.

#### Scenario: Sign-in from main
- **WHEN** the deploy steps run for a push to `main`
- **THEN** they sign in to Azure without any stored Azure secret

#### Scenario: Sign-in from another branch refused
- **WHEN** a workflow on another branch tries to sign in to Azure with the same identity
- **THEN** Azure refuses the sign-in
