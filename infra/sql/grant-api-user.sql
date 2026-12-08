-- Gives the API's managed identity access to read and write data, and nothing else. Safe to run again.
-- Run by the deployment identity after the migrations, with the sqlcmd variables ApiUserName and ApiClientId.
--
-- The user is created from the identity's CLIENT id. FROM EXTERNAL PROVIDER would look the identity up in
-- Entra, which needs the server to hold the Directory Readers role when a service principal runs it. The
-- database does not validate the id, so it must come from the deployment's output.
SET NOCOUNT ON;

DECLARE @name sysname = N'$(ApiUserName)';
DECLARE @sid varbinary(16) = CONVERT(varbinary(16), CONVERT(uniqueidentifier, '$(ApiClientId)'));
DECLARE @command nvarchar(max);

-- The identity was recreated: the user still carries the old one's id.
IF EXISTS (SELECT 1 FROM sys.database_principals WHERE name = @name AND sid <> @sid)
BEGIN
    SET @command = N'DROP USER ' + QUOTENAME(@name) + N';';
    EXEC (@command);
END;

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = @name)
BEGIN
    SET @command = N'CREATE USER ' + QUOTENAME(@name)
        + N' WITH SID = ' + CONVERT(nvarchar(34), @sid, 1) + N', TYPE = E;';
    EXEC (@command);
END;

SET @command = N'ALTER ROLE db_datareader ADD MEMBER ' + QUOTENAME(@name) + N';'
    + N'ALTER ROLE db_datawriter ADD MEMBER ' + QUOTENAME(@name) + N';';
EXEC (@command);
