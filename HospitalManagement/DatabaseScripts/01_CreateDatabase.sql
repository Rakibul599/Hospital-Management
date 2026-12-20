-- =============================================
-- 01. Create Database
-- =============================================
IF DB_ID(N'HospitalManagementDb') IS NULL
BEGIN
    CREATE DATABASE HospitalManagementDb;
END
GO
