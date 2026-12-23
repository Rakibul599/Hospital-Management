-- =============================================
-- 03. Table: Doctors
-- Status : 10 = Active, 20 = Inactive
-- Safe to run more than once.
-- =============================================
USE HospitalManagementDb;
GO

-- ---------- Table ----------
IF OBJECT_ID(N'dbo.Doctors', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Doctors
    (
        Id               INT            NOT NULL IDENTITY(1,1),
        FullName         NVARCHAR(100)  NOT NULL,
        Specialization   NVARCHAR(100)  NULL,
        Status           INT            NOT NULL CONSTRAINT DF_Doctors_Status       DEFAULT 10,
        CreationTime     DATETIME       NOT NULL CONSTRAINT DF_Doctors_CreationTime DEFAULT GETDATE(),
        ModificationTime DATETIME       NULL,

        CONSTRAINT PK_Doctors PRIMARY KEY (Id)
    );
END
GO

-- ---------- Upgrade: DATETIME2 -> DATETIME ----------
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Doctors')
           AND name = N'CreationTime' AND system_type_id = TYPE_ID(N'datetime2'))
BEGIN
    IF OBJECT_ID(N'dbo.DF_Doctors_CreationTime', N'D') IS NOT NULL
        ALTER TABLE dbo.Doctors DROP CONSTRAINT DF_Doctors_CreationTime;
    ALTER TABLE dbo.Doctors ALTER COLUMN CreationTime DATETIME NOT NULL;
    ALTER TABLE dbo.Doctors ADD CONSTRAINT DF_Doctors_CreationTime DEFAULT GETDATE() FOR CreationTime;
END
GO

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Doctors')
           AND name = N'ModificationTime' AND system_type_id = TYPE_ID(N'datetime2'))
BEGIN
    ALTER TABLE dbo.Doctors ALTER COLUMN ModificationTime DATETIME NULL;
END
GO

-- ---------- Seed data ----------
-- Only inserts doctors that do not exist yet.
-- Insert order matters: the doctor dropdown groups by Specialization
-- in the order each group's first doctor was added (by Id).
DECLARE @Seed TABLE (SortNo INT, FullName NVARCHAR(100), Specialization NVARCHAR(100));

INSERT INTO @Seed (SortNo, FullName, Specialization)
VALUES
    ( 1, N'Dr. M. Rahman',    N'Cardiology'),
    ( 2, N'Dr. S. Akter',     N'Medicine'),
    ( 3, N'Dr. K. Hossain',   N'Neurology'),
    ( 4, N'Dr. F. Chowdhury', N'Cardiology'),
    ( 5, N'Dr. A. Siddiqui',  N'Cardiology'),
    ( 6, N'Dr. R. Islam',     N'Medicine'),
    ( 7, N'Dr. N. Haque',     N'Medicine'),
    ( 8, N'Dr. T. Ahmed',     N'Neurology'),
    ( 9, N'Dr. J. Kabir',     N'Orthopedics'),
    (10, N'Dr. L. Sultana',   N'Orthopedics'),
    (11, N'Dr. H. Mahmud',    N'Gastroenterology'),
    (12, N'Dr. S. Parvin',    N'Gastroenterology'),
    (13, N'Dr. Z. Alam',      N'Nephrology'),
    (14, N'Dr. M. Begum',     N'Nephrology');

-- Dr. F. Chowdhury was seeded as Surgery in an earlier version of this script
UPDATE dbo.Doctors
SET    Specialization = N'Cardiology', ModificationTime = GETDATE()
WHERE  FullName = N'Dr. F. Chowdhury' AND Specialization = N'Surgery';

-- One row at a time, in SortNo order, so the identity values follow the list
DECLARE @SortNo INT = 1, @MaxSortNo INT = (SELECT MAX(SortNo) FROM @Seed);
WHILE @SortNo <= @MaxSortNo
BEGIN
    INSERT INTO dbo.Doctors (FullName, Specialization, Status)
    SELECT s.FullName, s.Specialization, 10
    FROM   @Seed s
    WHERE  s.SortNo = @SortNo
      AND  NOT EXISTS (SELECT 1 FROM dbo.Doctors d WHERE d.FullName = s.FullName);

    SET @SortNo += 1;
END
GO
