USE [PropertyTax];
GO

IF OBJECT_ID(N'dbo.LoginEvents', N'U') IS NOT NULL
    DROP TABLE dbo.LoginEvents;
GO

IF OBJECT_ID(N'dbo.Users', N'U') IS NOT NULL
    DROP TABLE dbo.Users;
GO

CREATE TABLE dbo.Users
(
    UserId             int            NOT NULL IDENTITY(1,1),
    UserName           nvarchar(100)  NOT NULL,
    PasswordHash       varbinary(64)  NOT NULL,
    PasswordSalt       varbinary(16)  NOT NULL,
    HashAlgorithm      nvarchar(30)   NOT NULL,
    Role               nvarchar(20)   NOT NULL,
    DisplayName        nvarchar(150)  NULL,
    IsActive           bit            NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT ((1)),
    MustChangePassword bit            NOT NULL CONSTRAINT DF_Users_MustChangePassword DEFAULT ((1)),
    LastLoginAt        datetime2      NULL,
    CreatedAt          datetime2      NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (sysdatetime()),
    CreatedBy          int            NULL,
    UpdatedAt          datetime2      NULL,
    UpdatedBy          int            NULL,
    CONSTRAINT PK_Users PRIMARY KEY CLUSTERED (UserId),
    CONSTRAINT UQ_Users_UserName UNIQUE (UserName),
    CONSTRAINT FK_Users_CreatedBy FOREIGN KEY (CreatedBy) REFERENCES dbo.Users (UserId),
    CONSTRAINT FK_Users_UpdatedBy FOREIGN KEY (UpdatedBy) REFERENCES dbo.Users (UserId)
);
GO

CREATE TABLE dbo.LoginEvents
(
    LoginEventId    bigint         NOT NULL IDENTITY(1,1),
    EventTime       datetime2      NOT NULL CONSTRAINT DF_LoginEvents_EventTime DEFAULT (sysdatetime()),
    UserId          int            NULL,
    UserNameAttempt nvarchar(100)  NOT NULL,
    Succeeded       bit            NOT NULL,
    FailureReason   nvarchar(100)  NULL,
    IpAddress       nvarchar(45)   NULL,
    CONSTRAINT PK_LoginEvents PRIMARY KEY CLUSTERED (LoginEventId),
    CONSTRAINT FK_LoginEvents_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId)
);
GO

SET IDENTITY_INSERT dbo.Users ON;

INSERT INTO dbo.Users (
    UserId, UserName, PasswordHash, PasswordSalt, HashAlgorithm, Role, DisplayName,
    IsActive, MustChangePassword, LastLoginAt, CreatedAt, CreatedBy, UpdatedAt, UpdatedBy
)
SELECT
    UserId, UserName, PasswordHash, PasswordSalt, HashAlgorithm, Role, DisplayName,
    IsActive, MustChangePassword, LastLoginAt, CreatedAt, NULL, UpdatedAt, NULL
FROM Audit.dbo.Users;

SET IDENTITY_INSERT dbo.Users OFF;
GO

-- Re-apply self FKs for CreatedBy/UpdatedBy after seed
UPDATE u
SET CreatedBy = a.CreatedBy,
    UpdatedBy = a.UpdatedBy
FROM dbo.Users u
INNER JOIN Audit.dbo.Users a ON a.UserId = u.UserId
WHERE (a.CreatedBy IS NOT NULL AND EXISTS (SELECT 1 FROM dbo.Users x WHERE x.UserId = a.CreatedBy))
   OR (a.UpdatedBy IS NOT NULL AND EXISTS (SELECT 1 FROM dbo.Users x WHERE x.UserId = a.UpdatedBy));
GO

SELECT 'Users' AS TableName, COUNT(*) AS RowCnt FROM dbo.Users
UNION ALL
SELECT 'LoginEvents', COUNT(*) FROM dbo.LoginEvents;
GO
