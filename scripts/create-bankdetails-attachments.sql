IF OBJECT_ID(N'dbo.BankDetailsAttachments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BankDetailsAttachments
    (
        AttachmentId     int IDENTITY(1,1) NOT NULL,
        BankDetailsId    int NOT NULL,
        SlotNumber       tinyint NOT NULL,
        OriginalFileName nvarchar(260) NOT NULL,
        StoredFileName   nvarchar(260) NOT NULL,
        ContentType      nvarchar(100) NULL,
        FileSizeBytes    bigint NOT NULL CONSTRAINT DF_BankDetailsAttachments_FileSize DEFAULT ((0)),
        UploadedBy       int NULL,
        UploadedAt       datetime2 NOT NULL CONSTRAINT DF_BankDetailsAttachments_UploadedAt DEFAULT (sysdatetime()),
        CONSTRAINT PK_BankDetailsAttachments PRIMARY KEY CLUSTERED (AttachmentId),
        CONSTRAINT UQ_BankDetailsAttachments_BankDetails_Slot UNIQUE (BankDetailsId, SlotNumber),
        CONSTRAINT CK_BankDetailsAttachments_Slot CHECK (SlotNumber IN (1, 2)),
        CONSTRAINT FK_BankDetailsAttachments_BankDetails FOREIGN KEY (BankDetailsId) REFERENCES dbo.BankDetails (BankDetailsId),
        CONSTRAINT FK_BankDetailsAttachments_UploadedBy FOREIGN KEY (UploadedBy) REFERENCES dbo.Users (UserId)
    );

    CREATE INDEX IX_BankDetailsAttachments_BankDetailsId
        ON dbo.BankDetailsAttachments (BankDetailsId);
END
GO

SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = N'BankDetailsAttachments';
GO
