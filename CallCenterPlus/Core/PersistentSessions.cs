using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;

namespace CallCenterPlus.Core;

// Sessions that survive an IIS restart or recycle: the data goes to SQL Server
// (sql/004_AppSession.sql) and the keys that protect the session cookie and the
// antiforgery tokens go to a folder.
public static class PersistentSessions
{
	private const string SchemaName = "dbo";
	private const string TableName = "AppSession";

	// Returns a warning for the log if the sessions will be kept in memory, or null.
	public static string? AddPersistentSessions(this WebApplicationBuilder builder)
	{
		AddKeys(builder);

		var connectionString = builder.Configuration.GetConnectionString("connectionString");
		string? warning = null;

		if (IsTableMissing(connectionString))
		{
			builder.Services.AddDistributedMemoryCache();
			warning = $"No existe la tabla {SchemaName}.{TableName}: las sesiones se guardan en memoria y se pierden al reiniciar la aplicación. Ejecuta sql/004_AppSession.sql y reinicia";
		}
		else
		{
			builder.Services.AddDistributedSqlServerCache(options =>
			{
				options.ConnectionString = connectionString;
				options.SchemaName = SchemaName;
				options.TableName = TableName;
			});
		}

		builder.Services.AddSession(options =>
		{
			options.IdleTimeout = TimeSpan.FromMinutes(30);
			// Own name: with the default one, SuperTransp on the same server would
			// overwrite this cookie, and entering one app would log out of the other.
			options.Cookie.Name = ".CallCenterPlus.Session";
			options.Cookie.HttpOnly = true;
			options.Cookie.IsEssential = true;
		});

		return warning;
	}

	// DataProtection:KeysFolder is a folder outside the published one, writable by
	// the application pool. When it is empty the keys stay in App_Data/keys.
	private static void AddKeys(WebApplicationBuilder builder)
	{
		// Fixed name: by default it is the path of the application, and moving it
		// would invalidate every session.
		var dataProtection = builder.Services.AddDataProtection().SetApplicationName("CallCenterPlus");

		var folder = builder.Configuration["DataProtection:KeysFolder"];
		if (string.IsNullOrWhiteSpace(folder))
		{
			dataProtection.PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")));
			return;
		}

		dataProtection.PersistKeysToFileSystem(new DirectoryInfo(folder));

		// Encrypted for this machine: a copy of the folder is useless in another one.
		if (OperatingSystem.IsWindows())
		{
			dataProtection.ProtectKeysWithDpapi(protectToLocalMachine: true);
		}
	}

	// Only true when the database answers that there is no table. If it does not
	// answer (SQL Server still starting after a reboot) the table is assumed to
	// exist, so the application does not stay with sessions in memory.
	private static bool IsTableMissing(string? connectionString)
	{
		try
		{
			using var connection = new SqlConnection(connectionString);
			connection.Open();

			using var cmd = new SqlCommand("SELECT OBJECT_ID(@TableName, 'U')", connection);
			cmd.Parameters.AddWithValue("@TableName", $"{SchemaName}.{TableName}");

			return cmd.ExecuteScalar() is null or DBNull;
		}
		catch (SqlException)
		{
			return false;
		}
	}
}
