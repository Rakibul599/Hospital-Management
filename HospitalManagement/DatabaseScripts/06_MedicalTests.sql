-- =============================================
-- 06. Table: MedicalTests
-- TestAmount is copied from TestCatalog when the test is recorded,
-- so later price changes do not change old bills.
-- Requires 04 (PatientRegistry) and 05 (TestCatalog).
-- Safe to run more than once.
-- =============================================
USE HospitalManagementDb;
GO

-- ---------- Sequence for SerialId (starts at 6000) ----------
IF OBJECT_ID(N'dbo.Seq_MedicalTests_SerialId', N'SO') IS NULL
BEGIN
    CREATE SEQUENCE dbo.Seq_MedicalTests_SerialId
        AS BIGINT
        START WITH 6000
        INCREMENT BY 1;
END
GO

-- ---------- Table ----------
IF OBJECT_ID(N'dbo.MedicalTests', N'U') IS NULL
BEGIN
CREATE TABLE dbo.MedicalTests
(
    Id               BIGINT         NOT NULL IDENTITY(1,1),
    SerialId         BIGINT         NOT NULL CONSTRAINT DF_MedicalTests_SerialId DEFAULT (NEXT VALUE FOR dbo.Seq_MedicalTests_SerialId),
    RegistryId       BIGINT         NOT NULL,  
    TestId           INT            NOT NULL,   
    TestDate         DATE           NOT NULL,
    TestAmount       DECIMAL(10, 2) NOT NULL,
    ResultRemarks    NVARCHAR(250)  NULL,
    CreationTime     DATETIME       NOT NULL CONSTRAINT DF_MedicalTests_CreationTime DEFAULT GETDATE(),
    ModificationTime DATETIME       NULL,

    CONSTRAINT PK_MedicalTests PRIMARY KEY (Id),
    CONSTRAINT FK_MedicalTests_PatientRegistry FOREIGN KEY (RegistryId) REFERENCES dbo.PatientRegistry (Id),
    CONSTRAINT FK_MedicalTests_TestCatalog     FOREIGN KEY (TestId)     REFERENCES dbo.TestCatalog (Id)
);


END
GO

-- ---------- Upgrade: DATETIME2 -> DATETIME ----------
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.MedicalTests')
           AND name = N'CreationTime' AND system_type_id = TYPE_ID(N'datetime2'))
BEGIN
    IF OBJECT_ID(N'dbo.DF_MedicalTests_CreationTime', N'D') IS NOT NULL
        ALTER TABLE dbo.MedicalTests DROP CONSTRAINT DF_MedicalTests_CreationTime;
    ALTER TABLE dbo.MedicalTests ALTER COLUMN CreationTime DATETIME NOT NULL;
    ALTER TABLE dbo.MedicalTests ADD CONSTRAINT DF_MedicalTests_CreationTime DEFAULT GETDATE() FOR CreationTime;
END
GO

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.MedicalTests')
           AND name = N'ModificationTime' AND system_type_id = TYPE_ID(N'datetime2'))
BEGIN
    ALTER TABLE dbo.MedicalTests ALTER COLUMN ModificationTime DATETIME NULL;
END
GO

-- ---------- Upgrade: existing database created before SerialId ----------
IF COL_LENGTH(N'dbo.MedicalTests', N'SerialId') IS NULL
BEGIN
    ALTER TABLE dbo.MedicalTests ADD SerialId BIGINT NULL;
END
GO

IF EXISTS (SELECT 1 FROM dbo.MedicalTests WHERE SerialId IS NULL)
BEGIN
    ;WITH Numbered AS (
        SELECT Id, 5999 + ROW_NUMBER() OVER (ORDER BY Id) AS NewSerialId
        FROM dbo.MedicalTests
        WHERE SerialId IS NULL
    )
    UPDATE m
    SET    m.SerialId = n.NewSerialId
    FROM   dbo.MedicalTests m
           INNER JOIN Numbered n ON n.Id = m.Id;
END
GO

IF EXISTS (
    SELECT 1
    FROM   sys.columns
    WHERE  object_id = OBJECT_ID(N'dbo.MedicalTests')
      AND  name = N'SerialId'
      AND  is_nullable = 1
)
BEGIN
    ALTER TABLE dbo.MedicalTests ALTER COLUMN SerialId BIGINT NOT NULL;
END
GO

IF OBJECT_ID(N'dbo.DF_MedicalTests_SerialId', N'D') IS NULL
BEGIN
    ALTER TABLE dbo.MedicalTests
        ADD CONSTRAINT DF_MedicalTests_SerialId DEFAULT (NEXT VALUE FOR dbo.Seq_MedicalTests_SerialId) FOR SerialId;
END
GO

IF OBJECT_ID(N'dbo.UQ_MedicalTests_SerialId', N'UQ') IS NULL
BEGIN
    ALTER TABLE dbo.MedicalTests ADD CONSTRAINT UQ_MedicalTests_SerialId UNIQUE (SerialId);
END
GO

DECLARE @NextTestSerial BIGINT = ISNULL((SELECT MAX(SerialId) FROM dbo.MedicalTests), 5999) + 1;
EXEC(N'ALTER SEQUENCE dbo.Seq_MedicalTests_SerialId RESTART WITH ' + @NextTestSerial + N';');
GO

-- ---------- Seed data (optional) ----------
-- Requires seed data from 04 (PatientRegistry) and 05 (TestCatalog).
-- Adds tests to the seeded registries H0002, H0003 and H0004. These are
-- already released, so their PaidAmount is raised by the same total to
-- keep their Due at 0.
-- Runs only once (skipped when MedicalTests already has rows).
IF NOT EXISTS (SELECT 1 FROM dbo.MedicalTests)
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;

    DECLARE @Seed TABLE (SortNo INT, RegistryId INT, TestName NVARCHAR(100), TestDate DATE, ResultRemarks NVARCHAR(250));

    INSERT INTO @Seed (SortNo, RegistryId, TestName, TestDate, ResultRemarks)
    VALUES
        -- H0002: Rokeya Begum, diabetic ketoacidosis
        ( 1, 2, N'Blood Sugar',        '20261127', N'22 mmol/L'),
        ( 2, 2, N'CBC',                '20261127', N'Normal'),
        ( 3, 2, N'Serum Creatinine',   '20261128', N'Normal'),
        ( 4, 2, N'Urine R/E',          '20261128', N'Ketone +'),
        -- H0003: Jamal Uddin, stroke
        ( 5, 3, N'CT Scan',            '20261205', N'Intracerebral bleed'),
        ( 6, 3, N'CBC',                '20261205', N'Normal'),
        ( 7, 3, N'ECG (Cardiogram)',   '20261205', N'Sinus rhythm'),
        ( 8, 3, N'Blood Sugar',        '20261205', N'7.8 mmol/L'),
        ( 9, 3, N'Serum Electrolytes', '20261206', N'Na low'),
        (10, 3, N'Serum Creatinine',   '20261206', N'Normal'),
        (11, 3, N'Urine R/E',          '20261206', N'Normal'),
        (12, 3, N'MRI',                '20261207', N'Bleed extending'),
        -- H0004: Abdul Karim, chest pain (observation)
        (13, 4, N'ECG (Cardiogram)',   '20260531', N'Normal'),
        (14, 4, N'CBC',                '20260531', N'Normal'),
        (15, 4, N'Blood Sugar',        '20260601', N'5.6 mmol/L');

    -- Only for registries that exist and are released (not admitted)
    INSERT INTO dbo.MedicalTests (RegistryId, TestId, TestDate, TestAmount, ResultRemarks)
    SELECT s.RegistryId, c.Id, s.TestDate, c.TestAmount, s.ResultRemarks
    FROM   @Seed s
           INNER JOIN dbo.TestCatalog     c ON c.TestName = s.TestName
           INNER JOIN dbo.PatientRegistry r ON r.Id = s.RegistryId AND r.Status <> 10
    ORDER BY s.SortNo;

    UPDATE r
    SET    r.PaidAmount = r.PaidAmount + t.Total
    FROM   dbo.PatientRegistry r
           INNER JOIN (SELECT RegistryId, SUM(TestAmount) AS Total
                       FROM dbo.MedicalTests GROUP BY RegistryId) t ON t.RegistryId = r.Id;

    COMMIT TRANSACTION;
END
GO
