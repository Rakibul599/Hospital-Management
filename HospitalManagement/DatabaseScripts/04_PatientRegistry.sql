-- =============================================
-- 04. Table: PatientRegistry (Admission)
-- Status        : 10 = Admitted, 20 = Released, 30 = Deceased
-- DateOfDeath,
-- ReasonOfDeath : filled only when a patient is released as Deceased (Status = 30)
-- Requires 02 (Patient) and 03 (Doctors).
-- Safe to run more than once.
-- =============================================
USE HospitalManagementDb;
GO

-- ---------- Sequence for SerialId (starts at 5000) ----------
IF OBJECT_ID(N'dbo.Seq_PatientRegistry_SerialId', N'SO') IS NULL
BEGIN
    CREATE SEQUENCE dbo.Seq_PatientRegistry_SerialId
        AS BIGINT
        START WITH 5000
        INCREMENT BY 1;
END
GO

-- ---------- Table ----------
IF OBJECT_ID(N'dbo.PatientRegistry', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PatientRegistry
    (
        Id               BIGINT         NOT NULL IDENTITY(1,1),
        SerialId         BIGINT         NOT NULL CONSTRAINT DF_PatientRegistry_SerialId DEFAULT (NEXT VALUE FOR dbo.Seq_PatientRegistry_SerialId),
        PatientId        BIGINT         NOT NULL,
        DoctorId         INT            NOT NULL,
        AdmitDate        DATETIME       NOT NULL,
        Diagnosis        VARCHAR(200)   NOT NULL,
        CabinNo          VARCHAR(50)    NOT NULL,
        CabinFeePerDay   DECIMAL(10, 2) NOT NULL,
        DoctorFee        DECIMAL(10, 2) NOT NULL,
        OtherCharges     DECIMAL(10, 2) NOT NULL CONSTRAINT DF_PatientRegistry_OtherCharges     DEFAULT 0,
        ReleaseDate      DATETIME       NULL,
        Status           INT            NOT NULL CONSTRAINT DF_PatientRegistry_Status           DEFAULT 10,
        CreationTime     DATETIME       NOT NULL CONSTRAINT DF_PatientRegistry_CreationTime     DEFAULT GETDATE(),
        ModificationTime DATETIME       NOT NULL CONSTRAINT DF_PatientRegistry_ModificationTime DEFAULT GETDATE(),
        DateOfDeath      DATE           NULL,
        ReasonOfDeath    VARCHAR(200)   NULL,

        CONSTRAINT PK_PatientRegistry PRIMARY KEY (Id),
        CONSTRAINT FK_PatientRegistry_Patient FOREIGN KEY (PatientId) REFERENCES dbo.Patient (Id),
        CONSTRAINT FK_PatientRegistry_Doctors FOREIGN KEY (DoctorId)  REFERENCES dbo.Doctors (Id)
    );

    CREATE INDEX IX_PatientRegistry_PatientId ON dbo.PatientRegistry (PatientId);
    CREATE INDEX IX_PatientRegistry_DoctorId  ON dbo.PatientRegistry (DoctorId);
END
GO

-- ---------- Upgrade: existing database created before these columns ----------
IF COL_LENGTH(N'dbo.PatientRegistry', N'DateOfDeath') IS NULL
BEGIN
    ALTER TABLE dbo.PatientRegistry ADD DateOfDeath DATE NULL;
END
GO

IF COL_LENGTH(N'dbo.PatientRegistry', N'ReasonOfDeath') IS NULL
BEGIN
    ALTER TABLE dbo.PatientRegistry ADD ReasonOfDeath VARCHAR(200) NULL;
END
GO

IF COL_LENGTH(N'dbo.PatientRegistry', N'SerialId') IS NULL
BEGIN
    ALTER TABLE dbo.PatientRegistry ADD SerialId BIGINT NULL;
END
GO

IF EXISTS (SELECT 1 FROM dbo.PatientRegistry WHERE SerialId IS NULL)
BEGIN
    ;WITH Numbered AS (
        SELECT Id, 4999 + ROW_NUMBER() OVER (ORDER BY Id) AS NewSerialId
        FROM dbo.PatientRegistry
        WHERE SerialId IS NULL
    )
    UPDATE r
    SET    r.SerialId = n.NewSerialId
    FROM   dbo.PatientRegistry r
           INNER JOIN Numbered n ON n.Id = r.Id;
END
GO

IF EXISTS (
    SELECT 1
    FROM   sys.columns
    WHERE  object_id = OBJECT_ID(N'dbo.PatientRegistry')
      AND  name = N'SerialId'
      AND  is_nullable = 1
)
BEGIN
    ALTER TABLE dbo.PatientRegistry ALTER COLUMN SerialId BIGINT NOT NULL;
END
GO

IF OBJECT_ID(N'dbo.DF_PatientRegistry_SerialId', N'D') IS NULL
BEGIN
    ALTER TABLE dbo.PatientRegistry
        ADD CONSTRAINT DF_PatientRegistry_SerialId DEFAULT (NEXT VALUE FOR dbo.Seq_PatientRegistry_SerialId) FOR SerialId;
END
GO

IF OBJECT_ID(N'dbo.UQ_PatientRegistry_SerialId', N'UQ') IS NULL
BEGIN
    ALTER TABLE dbo.PatientRegistry ADD CONSTRAINT UQ_PatientRegistry_SerialId UNIQUE (SerialId);
END
GO

DECLARE @NextRegistrySerial BIGINT = ISNULL((SELECT MAX(SerialId) FROM dbo.PatientRegistry), 4999) + 1;
EXEC(N'ALTER SEQUENCE dbo.Seq_PatientRegistry_SerialId RESTART WITH ' + @NextRegistrySerial + N';');
GO

-- ---------- Seed data (optional) ----------
-- Requires seed data from 02 (Patient) and 03 (Doctors)
IF NOT EXISTS (SELECT 1 FROM dbo.PatientRegistry)
BEGIN
    INSERT INTO dbo.PatientRegistry
        (PatientId, DoctorId, AdmitDate, Diagnosis, CabinNo, CabinFeePerDay, DoctorFee, OtherCharges, ReleaseDate, Status, DateOfDeath, ReasonOfDeath)
    VALUES
        (1, 1, '20261211', 'Cardiac attack (MI)',     'C-204', 3500.00,  8000.00, 0, NULL,                  10, NULL,       NULL),
        (2, 2, '20261127', 'Diabetic ketoacidosis',   'W-12',  1500.00,  4000.00, 0, '20261202',            20, NULL,       NULL),
        (3, 3, '20261205', 'Stroke',                  'ICU-3', 9000.00, 12000.00, 0, '2026-12-08T18:30:00', 30, '20261208', 'Massive intracerebral hemorrhage'),
        (1, 1, '20260531', 'Chest pain (observation)','C-110', 3000.00,  3000.00, 0, '20260603',            20, NULL,       NULL);
END
GO
