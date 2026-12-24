-- Horario laboral usado por el reporte "Tiempos de resolución por agente".
-- Se edita desde Ajustes > Horario laboral. Ejecutar una vez por base de
-- datos; se puede volver a ejecutar sin perder la configuración guardada.
--
-- Acceso: administradores y grupos con el módulo "Horario laboral" (se crea
-- abajo si no existe; asígnalo a los grupos en Ajustes > Agregar módulo a grupo).

IF NOT EXISTS (SELECT 1 FROM dbo.SecurityModule WHERE SecurityModuleName = 'Horario laboral')
BEGIN
	INSERT INTO dbo.SecurityModule (SecurityModuleName, SecurityModuleDescription)
	VALUES ('Horario laboral', 'Tiene permiso de ajustar los horarios y dias laborales');
END
GO

IF OBJECT_ID('dbo.WorkSchedule', 'U') IS NULL
BEGIN
	CREATE TABLE dbo.WorkSchedule
	(
		WorkScheduleId INT NOT NULL CONSTRAINT PK_WorkSchedule PRIMARY KEY,
		WorkdayStart TIME(0) NOT NULL,
		WorkdayEnd TIME(0) NOT NULL,
		Monday BIT NOT NULL,
		Tuesday BIT NOT NULL,
		Wednesday BIT NOT NULL,
		Thursday BIT NOT NULL,
		Friday BIT NOT NULL,
		Saturday BIT NOT NULL,
		Sunday BIT NOT NULL,
		ModifiedDate DATETIME NOT NULL CONSTRAINT DF_WorkSchedule_ModifiedDate DEFAULT (GETDATE()),
		CONSTRAINT CK_WorkSchedule_SingleRow CHECK (WorkScheduleId = 1),
		CONSTRAINT CK_WorkSchedule_Hours CHECK (WorkdayStart < WorkdayEnd)
	);
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.WorkSchedule WHERE WorkScheduleId = 1)
BEGIN
	INSERT INTO dbo.WorkSchedule (WorkScheduleId, WorkdayStart, WorkdayEnd, Monday, Tuesday, Wednesday, Thursday, Friday, Saturday, Sunday)
	VALUES (1, '08:00', '17:00', 1, 1, 1, 1, 1, 0, 0);
END
GO

CREATE OR ALTER PROCEDURE dbo.WorkSchedule_Get
AS
BEGIN
	SET NOCOUNT ON

	SELECT WorkdayStart, WorkdayEnd, Monday, Tuesday, Wednesday, Thursday, Friday, Saturday, Sunday
	FROM dbo.WorkSchedule
	WHERE WorkScheduleId = 1
END
GO

CREATE OR ALTER PROCEDURE dbo.WorkSchedule_Update
	@WorkdayStart TIME(0),
	@WorkdayEnd TIME(0),
	@Monday BIT,
	@Tuesday BIT,
	@Wednesday BIT,
	@Thursday BIT,
	@Friday BIT,
	@Saturday BIT,
	@Sunday BIT
AS
BEGIN
	SET NOCOUNT ON

	UPDATE dbo.WorkSchedule
	SET
		WorkdayStart = @WorkdayStart,
		WorkdayEnd = @WorkdayEnd,
		Monday = @Monday,
		Tuesday = @Tuesday,
		Wednesday = @Wednesday,
		Thursday = @Thursday,
		Friday = @Friday,
		Saturday = @Saturday,
		Sunday = @Sunday,
		ModifiedDate = GETDATE()
	WHERE WorkScheduleId = 1

	IF @@ROWCOUNT = 0
	BEGIN
		INSERT INTO dbo.WorkSchedule (WorkScheduleId, WorkdayStart, WorkdayEnd, Monday, Tuesday, Wednesday, Thursday, Friday, Saturday, Sunday)
		VALUES (1, @WorkdayStart, @WorkdayEnd, @Monday, @Tuesday, @Wednesday, @Thursday, @Friday, @Saturday, @Sunday)
	END
END
GO
