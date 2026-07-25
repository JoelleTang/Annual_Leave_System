/* =========================================================
   Annual Leave System - Database Script (SQL Server)
   Module: WEB2202 Web Programming
   Purpose: Create local SQL database schema for the project
   ========================================================= */

-- 1) Create Database (optional: remove if you already created DB)
IF DB_ID('AnnualLeaveSystemDB') IS NULL
BEGIN
    CREATE DATABASE AnnualLeaveSystemDB;
END
GO

USE AnnualLeaveSystemDB;
GO

/* =========================================================
   2) ASP.NET Identity Tables (NOTE)
   =========================================================
   This project uses ASP.NET Core Identity. In a typical setup,
   Identity tables (AspNetUsers, AspNetRoles, etc.) are created
   by Entity Framework Core migrations when the application runs.

   If your lecturer requires a full SQL schema for Identity too,
   tell me and I will generate the full Identity SQL script.
   ========================================================= */

-- 3) Create LeaveRequests table (custom application table)
IF OBJECT_ID('dbo.LeaveRequests', 'U') IS NOT NULL
    DROP TABLE dbo.LeaveRequests;
GO

CREATE TABLE dbo.LeaveRequests
(
    LeaveRequestId       INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    UserId               NVARCHAR(450) NOT NULL,  -- FK to AspNetUsers.Id (Identity)
    StartDate            DATE NOT NULL,
    EndDate              DATE NOT NULL,
    NumberOfDays         INT NOT NULL,
    Reason               NVARCHAR(500) NOT NULL,
    Status               NVARCHAR(20) NOT NULL,   -- Pending/Approved/Rejected/Withdrawn
    ManagerComments      NVARCHAR(500) NULL,
    ProcessedByUserId    NVARCHAR(450) NULL,      -- Manager/Admin who processed
    AttachmentFileName   NVARCHAR(260) NULL,
    CreatedAt            DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt            DATETIME2 NULL
);
GO

-- 4) Constraints for basic integrity
ALTER TABLE dbo.LeaveRequests
ADD CONSTRAINT CK_LeaveRequests_NumberOfDays_Positive CHECK (NumberOfDays > 0);
GO

ALTER TABLE dbo.LeaveRequests
ADD CONSTRAINT CK_LeaveRequests_ValidDateRange CHECK (EndDate >= StartDate);
GO

ALTER TABLE dbo.LeaveRequests
ADD CONSTRAINT CK_LeaveRequests_Status CHECK (Status IN ('Pending', 'Approved', 'Rejected', 'Withdrawn'));
GO

-- 5) Foreign Key (only works if AspNetUsers exists)
-- If Identity tables are created by migration, run the app once first,
-- then run this FK section (or keep it commented if your lecturer allows).
IF OBJECT_ID('dbo.AspNetUsers', 'U') IS NOT NULL
BEGIN
    ALTER TABLE dbo.LeaveRequests
    ADD CONSTRAINT FK_LeaveRequests_AspNetUsers_UserId
        FOREIGN KEY (UserId) REFERENCES dbo.AspNetUsers(Id)
        ON DELETE CASCADE;
END
GO

/* =========================================================
   6) Optional seed data (no passwords in SQL)
   =========================================================
   Passwords are hashed by ASP.NET Identity and should NOT be
   inserted via SQL in plain text. Demo credentials are listed
   in the report instead.

   You may seed sample leave requests only if you already have
   valid UserId values. Otherwise, seed through the app.
   ========================================================= */

PRINT 'Database schema created successfully.';
GO
