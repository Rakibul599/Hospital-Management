-- =============================================
-- 05. Table: TestCatalog
-- Status    : 10 = Active, 20 = Inactive
-- Category  : group shown in the Test Name dropdown (Blood Tests, Cardiac, Imaging, ...)
-- SortOrder : order of groups and of tests inside a group
--             (a group is placed by its smallest SortOrder)
-- Safe to run more than once.
-- =============================================
USE HospitalManagementDb;
GO

-- ---------- Table ----------
IF OBJECT_ID(N'dbo.TestCatalog', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TestCatalog
    (
        Id               INT            NOT NULL IDENTITY(1,1),
        TestName         NVARCHAR(100)  NOT NULL,
        TestAmount       DECIMAL(10, 2) NOT NULL,
        Status           INT            NOT NULL CONSTRAINT DF_TestCatalog_Status           DEFAULT 10,
        CreationTime     DATETIME       NOT NULL CONSTRAINT DF_TestCatalog_CreationTime     DEFAULT GETDATE(),
        ModificationTime DATETIME       NOT NULL CONSTRAINT DF_TestCatalog_ModificationTime DEFAULT GETDATE(),
        Category         NVARCHAR(50)   NULL,
        SortOrder        INT            NOT NULL CONSTRAINT DF_TestCatalog_SortOrder        DEFAULT 0,

        CONSTRAINT PK_TestCatalog PRIMARY KEY (Id),
        CONSTRAINT UQ_TestCatalog_TestName UNIQUE (TestName)
    );
END
GO

-- ---------- Upgrade: DATETIME2 -> DATETIME ----------
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.TestCatalog')
           AND name = N'CreationTime' AND system_type_id = TYPE_ID(N'datetime2'))
BEGIN
    IF OBJECT_ID(N'dbo.DF_TestCatalog_CreationTime', N'D') IS NOT NULL
        ALTER TABLE dbo.TestCatalog DROP CONSTRAINT DF_TestCatalog_CreationTime;
    ALTER TABLE dbo.TestCatalog ALTER COLUMN CreationTime DATETIME NOT NULL;
    ALTER TABLE dbo.TestCatalog ADD CONSTRAINT DF_TestCatalog_CreationTime DEFAULT GETDATE() FOR CreationTime;
END
GO

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.TestCatalog')
           AND name = N'ModificationTime' AND system_type_id = TYPE_ID(N'datetime2'))
BEGIN
    IF OBJECT_ID(N'dbo.DF_TestCatalog_ModificationTime', N'D') IS NOT NULL
        ALTER TABLE dbo.TestCatalog DROP CONSTRAINT DF_TestCatalog_ModificationTime;
    ALTER TABLE dbo.TestCatalog ALTER COLUMN ModificationTime DATETIME NOT NULL;
    ALTER TABLE dbo.TestCatalog ADD CONSTRAINT DF_TestCatalog_ModificationTime DEFAULT GETDATE() FOR ModificationTime;
END
GO

-- ---------- Upgrade: existing database created before these columns ----------
IF COL_LENGTH(N'dbo.TestCatalog', N'Category') IS NULL
BEGIN
    ALTER TABLE dbo.TestCatalog ADD Category NVARCHAR(50) NULL;
END
GO

IF COL_LENGTH(N'dbo.TestCatalog', N'SortOrder') IS NULL
BEGIN
    ALTER TABLE dbo.TestCatalog ADD SortOrder INT NOT NULL
        CONSTRAINT DF_TestCatalog_SortOrder DEFAULT 0;
END
GO

-- ---------- Seed data ----------
DECLARE @Catalog TABLE (TestName NVARCHAR(100), TestAmount DECIMAL(10, 2), Category NVARCHAR(50), SortOrder INT);

INSERT INTO @Catalog (TestName, TestAmount, Category, SortOrder)
VALUES
    -- Blood Tests
    (N'CBC',                        600.00, N'Blood Tests',  10),
    (N'Blood Sugar',                200.00, N'Blood Tests',  20),
    (N'HbA1c',                     1200.00, N'Blood Tests',  30),
    (N'Lipid Profile',             1200.00, N'Blood Tests',  40),
    (N'Troponin I',                1500.00, N'Blood Tests',  50),
    (N'Serum Creatinine',           500.00, N'Blood Tests',  60),
    (N'Serum Electrolytes',        1500.00, N'Blood Tests',  70),
    (N'Liver Function Test (LFT)', 1500.00, N'Blood Tests',  80),
    (N'Thyroid Profile',           1800.00, N'Blood Tests',  90),
    -- Cardiac
    (N'ECG (Cardiogram)',           500.00, N'Cardiac',     110),
    (N'Echocardiogram',            3000.00, N'Cardiac',     120),
    (N'ETT (Stress Test)',         4000.00, N'Cardiac',     130),
    (N'Angiogram',                18000.00, N'Cardiac',     140),
    -- Imaging
    (N'Chest X-Ray',                800.00, N'Imaging',     210),
    (N'Ultrasonography',           1500.00, N'Imaging',     220),
    (N'CT Scan',                   6000.00, N'Imaging',     230),
    (N'MRI',                      12000.00, N'Imaging',     240),
    -- Others
    (N'Urine R/E',                  300.00, N'Others',      310);

-- Set category + order on tests that already exist (price is not changed)
UPDATE t
SET    t.Category = c.Category, t.SortOrder = c.SortOrder, t.ModificationTime = GETDATE()
FROM   dbo.TestCatalog t
       INNER JOIN @Catalog c ON c.TestName = t.TestName
WHERE  t.Category IS NULL OR t.Category <> c.Category OR t.SortOrder <> c.SortOrder;

-- Add tests that do not exist yet
INSERT INTO dbo.TestCatalog (TestName, TestAmount, Category, SortOrder, Status)
SELECT c.TestName, c.TestAmount, c.Category, c.SortOrder, 10
FROM   @Catalog c
WHERE  NOT EXISTS (SELECT 1 FROM dbo.TestCatalog t WHERE t.TestName = c.TestName)
ORDER BY c.SortOrder;
GO
