-- =============================================
-- 07. Table: Transactions
-- Stores all payments for a PatientRegistry (initial admission payment,
-- partial payments, and final release payment).
-- Also migrates existing PatientRegistry.PaidAmount rows and drops PaidAmount
-- from dbo.PatientRegistry.
-- Safe to run more than once.
-- =============================================
USE HospitalManagementDb;
GO

IF OBJECT_ID(N'dbo.Transactions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Transactions
    (
        Id          BIGINT         NOT NULL IDENTITY(1,1),
        RegistryId  BIGINT         NOT NULL,
        Amount      DECIMAL(10, 2) NOT NULL,
        PaymentDate DATETIME       NOT NULL CONSTRAINT DF_Transactions_PaymentDate DEFAULT GETDATE(),

        CONSTRAINT PK_Transactions PRIMARY KEY (Id),
        CONSTRAINT FK_Transactions_PatientRegistry FOREIGN KEY (RegistryId) REFERENCES dbo.PatientRegistry (Id)
    );

    CREATE INDEX IX_Transactions_RegistryId  ON dbo.Transactions (RegistryId);
    CREATE INDEX IX_Transactions_PaymentDate ON dbo.Transactions (PaymentDate);
END
GO

-- Migrate existing PaidAmount values before dropping the column
IF COL_LENGTH(N'dbo.PatientRegistry', N'PaidAmount') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.Transactions)
    BEGIN
        INSERT INTO dbo.Transactions (RegistryId, Amount, PaymentDate)
        SELECT Id, PaidAmount, AdmitDate
        FROM   dbo.PatientRegistry
        WHERE  PaidAmount > 0;
    END

    ALTER TABLE dbo.PatientRegistry DROP COLUMN PaidAmount;
END
GO
