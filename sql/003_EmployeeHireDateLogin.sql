-- Ingreso al portal de solicitudes con cédula y fecha de ingreso a la empresa.
-- Ejecutar una vez por base de datos; se puede volver a ejecutar sin perder datos.
--
-- Después de ejecutarlo hay que CARGAR las fechas en Employee.HireDate (ver
-- README.md): quien no tenga fecha no puede entrar al portal.

IF COL_LENGTH('dbo.Employee', 'HireDate') IS NULL
	ALTER TABLE dbo.Employee ADD HireDate DATE NULL;
GO

-- One row per cédula tried. Includes cédulas that are not registered: they must
-- be locked like the others, or the lock itself would reveal which ones exist.
IF OBJECT_ID('dbo.EmployeeLogin', 'U') IS NULL
BEGIN
	CREATE TABLE dbo.EmployeeLogin
	(
		EmployeeIdNumber INT NOT NULL CONSTRAINT PK_EmployeeLogin PRIMARY KEY,
		RecentFailures INT NOT NULL, -- in a row, for the short lock
		DailyFailures INT NOT NULL,  -- on the day of LastAttempt, for the daily limit
		LastAttempt DATETIME2(0) NOT NULL,
		LockedUntil DATETIME2(0) NULL,
		LastLogin DATETIME2(0) NULL
	);
END
GO

-- Counts the attempt as failed BEFORE the date is checked; EmployeeLogin_Succeed
-- takes it back. Counting it afterwards would let many simultaneous requests be
-- checked before the lock takes effect.
CREATE OR ALTER PROCEDURE dbo.EmployeeLogin_BeginAttempt
	@EmployeeIdNumber INT,
	@MaxRecentFailures INT,
	@LockMinutes INT,
	@MaxDailyFailures INT
AS
BEGIN
	SET NOCOUNT ON
	SET XACT_ABORT ON

	DECLARE @Now DATETIME2(0) = SYSDATETIME(), @Exists BIT = 0,
		@Recent INT = 0, @Daily INT = 0, @LastAttempt DATETIME2(0), @LockedUntil DATETIME2(0)

	BEGIN TRANSACTION

	SELECT @Exists = 1, @Recent = RecentFailures, @Daily = DailyFailures, @LastAttempt = LastAttempt, @LockedUntil = LockedUntil
	FROM dbo.EmployeeLogin WITH (UPDLOCK, HOLDLOCK)
	WHERE EmployeeIdNumber = @EmployeeIdNumber

	IF @LockedUntil > @Now
	BEGIN
		COMMIT TRANSACTION
		SELECT CAST(0 AS BIT) AS Allowed, @LockedUntil AS LockedUntil,
			CAST(CASE WHEN @Daily >= @MaxDailyFailures THEN 1 ELSE 0 END AS BIT) AS IsDailyLimit
		RETURN
	END

	IF CAST(@LastAttempt AS DATE) < CAST(@Now AS DATE)
		SET @Daily = 0

	-- A finished lock, or a pause as long as one, starts the short count again
	IF @LockedUntil IS NOT NULL OR @LastAttempt < DATEADD(MINUTE, -@LockMinutes, @Now)
		SET @Recent = 0

	SELECT @Recent += 1, @Daily += 1

	SET @LockedUntil = CASE
		WHEN @Daily >= @MaxDailyFailures THEN DATEADD(DAY, 1, CAST(CAST(@Now AS DATE) AS DATETIME2(0)))
		WHEN @Recent >= @MaxRecentFailures THEN DATEADD(MINUTE, @LockMinutes, @Now)
	END

	IF @Exists = 0
		INSERT INTO dbo.EmployeeLogin (EmployeeIdNumber, RecentFailures, DailyFailures, LastAttempt, LockedUntil)
		VALUES (@EmployeeIdNumber, @Recent, @Daily, @Now, @LockedUntil)
	ELSE
		UPDATE dbo.EmployeeLogin
		SET RecentFailures = @Recent, DailyFailures = @Daily, LastAttempt = @Now, LockedUntil = @LockedUntil
		WHERE EmployeeIdNumber = @EmployeeIdNumber

	COMMIT TRANSACTION

	-- LockedUntil has a value here when this was the last attempt allowed
	SELECT CAST(1 AS BIT) AS Allowed, @LockedUntil AS LockedUntil,
		CAST(CASE WHEN @Daily >= @MaxDailyFailures THEN 1 ELSE 0 END AS BIT) AS IsDailyLimit
END
GO

-- Takes back the attempt that turned out to be right and returns the previous
-- login. The other failures of the day stay: otherwise, each time the employee
-- entered, whoever is guessing their date would get all the attempts back.
CREATE OR ALTER PROCEDURE dbo.EmployeeLogin_Succeed
	@EmployeeIdNumber INT
AS
BEGIN
	SET NOCOUNT ON

	UPDATE dbo.EmployeeLogin
	SET RecentFailures = 0,
		DailyFailures = CASE WHEN DailyFailures > 0 THEN DailyFailures - 1 ELSE 0 END,
		LockedUntil = NULL,
		LastLogin = SYSDATETIME()
	OUTPUT deleted.LastLogin AS PreviousLogin
	WHERE EmployeeIdNumber = @EmployeeIdNumber

	-- Forgets old attempts of cédulas that never entered, so the table does not grow
	DELETE TOP (500) FROM dbo.EmployeeLogin WITH (READPAST)
	WHERE LastLogin IS NULL AND LastAttempt < DATEADD(DAY, -2, SYSDATETIME())
END
GO
