-- Sesiones de los usuarios, para que un reinicio de IIS no mande a todos al login.
-- Se puede volver a ejecutar sin perder datos. Reinicia la aplicación después.
--
-- La estructura es la que exige Microsoft.Extensions.Caching.SqlServer. La
-- aplicación borra las filas vencidas, y necesita permiso para leer y escribir
-- (db_datareader y db_datawriter).

IF OBJECT_ID('dbo.AppSession', 'U') IS NULL
BEGIN
	CREATE TABLE dbo.AppSession
	(
		Id NVARCHAR(449) COLLATE SQL_Latin1_General_CP1_CS_AS NOT NULL,
		[Value] VARBINARY(MAX) NOT NULL,
		ExpiresAtTime DATETIMEOFFSET NOT NULL,
		SlidingExpirationInSeconds BIGINT NULL,
		AbsoluteExpiration DATETIMEOFFSET NULL,
		CONSTRAINT PK_AppSession PRIMARY KEY CLUSTERED (Id)
	);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.AppSession') AND name = 'IX_AppSession_ExpiresAtTime')
	CREATE NONCLUSTERED INDEX IX_AppSession_ExpiresAtTime ON dbo.AppSession (ExpiresAtTime);
GO
