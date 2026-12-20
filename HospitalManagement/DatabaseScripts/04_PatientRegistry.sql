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

-- ---------- Table ----------
IF OBJECT_ID(N'dbo.PatientRegistry', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PatientRegistry
    (
        Id               BIGINT            NOT NULL IDENTITY(1,1),
        PatientId        BIGINT            NOT NULL,
        DoctorId         INT            NOT NULL,
        AdmitDate        DATETIME       NOT NULL,
        Diagnosis        VARCHAR(200)   NOT NULL,
        CabinNo          VARCHAR(50)    NOT NULL,
        CabinFeePerDay   DECIMAL(10, 2) NOT NULL,
        DoctorFee        DECIMAL(10, 2) NOT NULL,
        OtherCharges     DECIMAL(10, 2) NOT NULL CONSTRAINT DF_PatientRegistry_OtherCharges     DEFAULT 0,
        PaidAmount       DECIMAL(10, 2) NOT NULL,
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

-- ---------- Seed data (optional) ----------
-- Requires seed data from 02 (Patient) and 03 (Doctors)
IF NOT EXISTS (SELECT 1 FROM dbo.PatientRegistry)
BEGIN
    INSERT INTO dbo.PatientRegistry
        (PatientId, DoctorId, AdmitDate, Diagnosis, CabinNo, CabinFeePerDay, DoctorFee, OtherCharges, PaidAmount, ReleaseDate, Status, DateOfDeath, ReasonOfDeath)
    VALUES
        (1, 1, '20261211', 'Cardiac attack (MI)',     'C-204', 3500.00,  8000.00, 0, 10000.00, NULL,                  10, NULL,       NULL),
        (2, 2, '20261127', 'Diabetic ketoacidosis',   'W-12',  1500.00,  4000.00, 0, 11500.00, '20261202',            20, NULL,       NULL),
        (3, 3, '20261205', 'Stroke',                  'ICU-3', 9000.00, 12000.00, 0, 39000.00, '2026-12-08T18:30:00', 30, '20261208', 'Massive intracerebral hemorrhage'),
        (1, 1, '20260531', 'Chest pain (observation)','C-110', 3000.00,  3000.00, 0, 12000.00, '20260603',            20, NULL,       NULL);
END
GO
