# Spec Delta

## MODIFIED Requirements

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
