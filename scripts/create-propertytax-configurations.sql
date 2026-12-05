USE [PropertyTax];
GO

IF OBJECT_ID(N'dbo.Configurations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Configurations
    (
        Id          int            NOT NULL IDENTITY(1,1),
        ConfigKey   nvarchar(100)  NOT NULL,
        ConfigValue nvarchar(500)  NOT NULL,
        IsActive    bit            NOT NULL CONSTRAINT DF_Configurations_IsActive DEFAULT ((1)),
        CONSTRAINT PK_Configurations PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_Configurations_ConfigKey UNIQUE (ConfigKey)
    );
END
GO

-- Seed from Audit if Tax table is empty
IF NOT EXISTS (SELECT 1 FROM dbo.Configurations)
BEGIN
    SET IDENTITY_INSERT dbo.Configurations ON;

    INSERT INTO dbo.Configurations (Id, ConfigKey, ConfigValue, IsActive)
    SELECT Id, ConfigKey, ConfigValue, IsActive
    FROM Audit.dbo.Configurations;

    SET IDENTITY_INSERT dbo.Configurations OFF;
END
GO

SELECT 'Configurations' AS TableName, COUNT(*) AS RowCnt FROM dbo.Configurations;
GO
