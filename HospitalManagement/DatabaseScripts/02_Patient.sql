-- =============================================
-- 02. Table: Patient
-- Gender     : 1 = Male, 2 = Female, 3 = Other
-- BloodGroup : 1 = A+, 2 = A-, 3 = B+, 4 = B-, 5 = AB+, 6 = AB-, 7 = O+, 8 = O-
-- Safe to run more than once.
-- =============================================
USE HospitalManagementDb;
GO

-- ---------- Table ----------
IF OBJECT_ID(N'dbo.Patient', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Patient
    (
        Id                BIGINT            NOT NULL IDENTITY(1,1),
        FullName          NVARCHAR(60)   NOT NULL,
        Age               INT            NOT NULL,
        Gender            INT            NOT NULL,
        BloodGroup        INT            NULL,
        Phone             VARCHAR(20)    NULL,
        Address           VARCHAR(150)   NULL,
        EmergencyContract VARCHAR(20)    NULL,
        CreationTime      DATETIME       NOT NULL CONSTRAINT DF_Patient_CreationTime     DEFAULT GETDATE(),
        ModificationTime  DATETIME       NOT NULL CONSTRAINT DF_Patient_ModificationTime DEFAULT GETDATE(),

        CONSTRAINT PK_Patient PRIMARY KEY (Id)
    );
END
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
