-- =============================================
-- 02. Table: Patient
-- Gender     : 1 = Male, 2 = Female, 3 = Other
-- BloodGroup : 1 = A+, 2 = A-, 3 = B+, 4 = B-, 5 = AB+, 6 = AB-, 7 = O+, 8 = O-
-- Safe to run more than once.
-- =============================================
USE HospitalManagementDb;
GO

-- ---------- Sequence for SerialId (starts at 1000) ----------
IF OBJECT_ID(N'dbo.Seq_Patient_SerialId', N'SO') IS NULL
BEGIN
    CREATE SEQUENCE dbo.Seq_Patient_SerialId
        AS BIGINT
        START WITH 1000
        INCREMENT BY 1;
END
GO

-- ---------- Table ----------
IF OBJECT_ID(N'dbo.Patient', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Patient
    (
        Id                BIGINT         NOT NULL IDENTITY(1,1),
        SerialId          BIGINT         NOT NULL CONSTRAINT DF_Patient_SerialId DEFAULT (NEXT VALUE FOR dbo.Seq_Patient_SerialId),
        FullName          NVARCHAR(60)   NOT NULL,
        Age               INT            NOT NULL,
        Gender            INT            NOT NULL,
        BloodGroup        INT            NULL,
        Phone             VARCHAR(20)    NULL,
        Address           VARCHAR(150)   NULL,
        EmergencyContract VARCHAR(20)    NULL,
        CreationTime      DATETIME       NOT NULL CONSTRAINT DF_Patient_CreationTime     DEFAULT GETDATE(),
        ModificationTime  DATETIME       NOT NULL CONSTRAINT DF_Patient_ModificationTime DEFAULT GETDATE(),

        CONSTRAINT PK_Patient PRIMARY KEY (Id),
        CONSTRAINT UQ_Patient_SerialId UNIQUE (SerialId)
    );
END
GO

-- ---------- Upgrade: existing database created before SerialId ----------
IF COL_LENGTH(N'dbo.Patient', N'SerialId') IS NULL
BEGIN
    ALTER TABLE dbo.Patient ADD SerialId BIGINT NULL;
END
GO

IF EXISTS (SELECT 1 FROM dbo.Patient WHERE SerialId IS NULL)
BEGIN
    ;WITH Numbered AS (
        SELECT Id, 999 + ROW_NUMBER() OVER (ORDER BY Id) AS NewSerialId
        FROM dbo.Patient
        WHERE SerialId IS NULL
    )
    UPDATE p
    SET    p.SerialId = n.NewSerialId
    FROM   dbo.Patient p
           INNER JOIN Numbered n ON n.Id = p.Id;
END
GO

IF EXISTS (
    SELECT 1
    FROM   sys.columns
    WHERE  object_id = OBJECT_ID(N'dbo.Patient')
      AND  name = N'SerialId'
      AND  is_nullable = 1
)
BEGIN
    ALTER TABLE dbo.Patient ALTER COLUMN SerialId BIGINT NOT NULL;
END
GO

IF OBJECT_ID(N'dbo.DF_Patient_SerialId', N'D') IS NULL
BEGIN
    ALTER TABLE dbo.Patient
        ADD CONSTRAINT DF_Patient_SerialId DEFAULT (NEXT VALUE FOR dbo.Seq_Patient_SerialId) FOR SerialId;
END
GO

IF OBJECT_ID(N'dbo.UQ_Patient_SerialId', N'UQ') IS NULL
BEGIN
    ALTER TABLE dbo.Patient ADD CONSTRAINT UQ_Patient_SerialId UNIQUE (SerialId);
END
GO

DECLARE @NextSerial BIGINT = ISNULL((SELECT MAX(SerialId) FROM dbo.Patient), 999) + 1;
EXEC(N'ALTER SEQUENCE dbo.Seq_Patient_SerialId RESTART WITH ' + @NextSerial + N';');
GO

-- ---------- Seed data (optional) ----------
IF NOT EXISTS (SELECT 1 FROM dbo.Patient)
BEGIN
    INSERT INTO dbo.Patient (FullName, Age, Gender, BloodGroup, Phone, Address, EmergencyContract)
    VALUES
        (N'Abdul Karim',  60, 1, 3, '01711-000001', 'Mirpur, Dhaka', '01811-000001'),
        (N'Rokeya Begum', 52, 2, 7, '01711-000002', 'Uttara, Dhaka', '01811-000002'),
        (N'Jamal Uddin',  74, 1, 1, '01711-000003', 'Gazipur',       '01811-000003');
END
GO
