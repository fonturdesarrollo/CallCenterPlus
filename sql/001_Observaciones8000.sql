-- Observaciones del técnico de hasta 8000 caracteres (commit 1c30b1c).
-- Sin este script, TicketDetail_AddOrEdit sigue cortando el texto en 1500.
-- Se puede volver a ejecutar: solo amplía las columnas que aún sean más cortas.

IF COL_LENGTH('dbo.TicketDetail', 'TicketDetailRemarksByTechnician') BETWEEN 1 AND 7999
	ALTER TABLE dbo.TicketDetail ALTER COLUMN TicketDetailRemarksByTechnician VARCHAR(8000) NULL;
GO

IF COL_LENGTH('dbo.TicketDetail', 'TicketDetailProcessDescrption') <> -1
	ALTER TABLE dbo.TicketDetail ALTER COLUMN TicketDetailProcessDescrption VARCHAR(MAX) NULL;
GO

IF COL_LENGTH('dbo.SecurityLogbook', 'ActionDescription') <> -1
	ALTER TABLE dbo.SecurityLogbook ALTER COLUMN ActionDescription VARCHAR(MAX) NOT NULL;
GO

-- Las vistas guardan los tipos de columna al crearse; se refrescan para que
-- devuelvan los nuevos tamaños.
DECLARE @view NVARCHAR(300);
DECLARE views CURSOR LOCAL FAST_FORWARD FOR
	SELECT DISTINCT QUOTENAME(OBJECT_SCHEMA_NAME(d.referencing_id)) + '.' + QUOTENAME(OBJECT_NAME(d.referencing_id))
	FROM sys.sql_expression_dependencies d
	JOIN sys.views v ON v.object_id = d.referencing_id
	WHERE d.referenced_id IN (OBJECT_ID('dbo.TicketDetail'), OBJECT_ID('dbo.SecurityLogbook'));
OPEN views;
FETCH NEXT FROM views INTO @view;
WHILE @@FETCH_STATUS = 0
BEGIN
	EXEC sp_refreshview @view;
	FETCH NEXT FROM views INTO @view;
END
CLOSE views;
DEALLOCATE views;
GO

CREATE OR ALTER PROCEDURE [dbo].[TicketDetail_AddOrEdit]
	@TicketDetailId INT,
	@TicketId INT,
	@SecurityUserId INT,
	@TicketDetailRemarksByTechnician VARCHAR(8000),
	@TicketDetailMinutesByTechnician INT,
	@TicketDetailEndDateByTechnician SMALLDATETIME,
	@TicketStatusId INT, 
	@TicketDetailProcessDescrption VARCHAR(MAX)
AS
BEGIN
	SET NOCOUNT ON

	IF @TicketDetailId = 0
	BEGIN
		INSERT INTO TicketDetail(TicketId, SecurityUserId, TicketDetailRemarksByTechnician, TicketDetailMinutesByTechnician, TicketDetailEndDateByTechnician, TicketStatusId, TicketDetailProcessDescrption)
		VALUES(@TicketId, @SecurityUserId, @TicketDetailRemarksByTechnician, @TicketDetailMinutesByTechnician, @TicketDetailEndDateByTechnician, @TicketStatusId, @TicketDetailProcessDescrption)
		SELECT @@IDENTITY
	END

	ELSE
	BEGIN
		UPDATE TicketDetail
		SET
			@TicketStatusId = @TicketStatusId

		WHERE TicketDetailId   = @TicketDetailId
	END

	BEGIN
		UPDATE Ticket
		SET
			TicketStatusId = @TicketStatusId

		WHERE TicketId   = @TicketId
	END
END
GO

CREATE OR ALTER PROCEDURE [dbo].[Security_LogbookAdd]
	@DeviceIP VARCHAR(50),
	@DeviceType VARCHAR(50),
	@DeviceBrowser VARCHAR(50),
	@DeviceOperatingSystem VARCHAR(100),
	@UserFullName VARCHAR(100),
	@UserLogin VARCHAR(50),
	@UserState VARCHAR(50),
	@ActionDescription VARCHAR(MAX),
	@SecurityUserId INT
AS
BEGIN
	SET NOCOUNT ON
	BEGIN
		INSERT INTO SecurityLogbook(SecurityLogbookDate, DeviceIP, DeviceType, DeviceBrowser, DeviceOperatingSystem, UserFullName, UserLogin, UserState, ActionDescription, SecurityUserId)
		VALUES(GETDATE(), @DeviceIP, @DeviceType, @DeviceBrowser, @DeviceOperatingSystem, @UserFullName,@UserLogin, @UserState, @ActionDescription, @SecurityUserId)
		SELECT @@IDENTITY
	END
END
GO
