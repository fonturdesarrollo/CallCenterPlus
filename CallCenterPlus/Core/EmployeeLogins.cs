using CallCenterPlus.Core.Data;
using CallCenterPlus.Models;
using Microsoft.Data.SqlClient;
using System.Data;

namespace CallCenterPlus.Core
{
	// Login of the request portal: cédula + hire date (see sql/003_EmployeeHireDateLogin.sql).
	// The date is not a real secret, so what protects it is the limit of attempts.
	public class EmployeeLogins : IEmployeeLogins
	{
		public const int MaxRecentFailures = 5;
		public const int LockMinutes = 15;
		public const int MaxDailyFailures = 10;

		// Older dates are fillers such as 01/01/1900, which anyone would try first.
		private static readonly DateOnly OldestHireDate = new(1950, 1, 1);

		private readonly ISqlConnectionFactory _connectionFactory;
		private readonly IEmployees _employees;

		public EmployeeLogins(ISqlConnectionFactory connectionFactory, IEmployees employees)
		{
			_connectionFactory = connectionFactory;
			_employees = employees;
		}

		public EmployeeLoginOutcome Login(int employeeIdNumber, DateOnly hireDate)
		{
			var (allowed, lockedUntil, isDailyLimit) = BeginAttempt(employeeIdNumber);
			if (!allowed)
			{
				return new EmployeeLoginOutcome(EmployeeLoginResult.Locked, LockedUntil: lockedUntil, IsDailyLimit: isDailyLimit);
			}

			var registered = _employees.GetHireDates(employeeIdNumber);
			var withDate = registered.Where(e => e.HireDate >= OldestHireDate).ToList();
			var matches = withDate.Where(e => e.HireDate == hireDate).ToList();

			if (matches.Count == 0)
			{
				var reason = registered.Count == 0 ? "cédula no registrada"
					: withDate.Count == 0 ? "empleado sin fecha de ingreso cargada"
					: "fecha de ingreso incorrecta";
				return new EmployeeLoginOutcome(EmployeeLoginResult.Invalid, FailureReason: reason,
					LockedUntil: lockedUntil, IsDailyLimit: isDailyLimit);
			}

			// Entering as either of them could show someone else's tickets.
			if (matches.Count > 1)
			{
				return new EmployeeLoginOutcome(EmployeeLoginResult.Repeated,
					FailureReason: "cédula repetida con la misma fecha de ingreso",
					LockedUntil: lockedUntil, IsDailyLimit: isDailyLimit);
			}

			return new EmployeeLoginOutcome(EmployeeLoginResult.Valid, matches[0].Employee, Succeed(employeeIdNumber));
		}

		private (bool Allowed, DateTime? LockedUntil, bool IsDailyLimit) BeginAttempt(int employeeIdNumber) =>
			Execute("EmployeeLogin_BeginAttempt", employeeIdNumber, cmd =>
			{
				cmd.Parameters.Add("@MaxRecentFailures", SqlDbType.Int).Value = MaxRecentFailures;
				cmd.Parameters.Add("@LockMinutes", SqlDbType.Int).Value = LockMinutes;
				cmd.Parameters.Add("@MaxDailyFailures", SqlDbType.Int).Value = MaxDailyFailures;

				using SqlDataReader reader = cmd.ExecuteReader();
				reader.Read();
				return ((bool)reader["Allowed"], reader["LockedUntil"] as DateTime?, (bool)reader["IsDailyLimit"]);
			});

		private DateTime? Succeed(int employeeIdNumber) =>
			Execute("EmployeeLogin_Succeed", employeeIdNumber, cmd => cmd.ExecuteScalar() as DateTime?);

		private T Execute<T>(string procedure, int employeeIdNumber, Func<SqlCommand, T> run)
		{
			try
			{
				using SqlConnection connection = _connectionFactory.CreateConnection();
				connection.Open();

				using SqlCommand cmd = new(procedure, connection) { CommandType = CommandType.StoredProcedure };
				cmd.Parameters.Add("@EmployeeIdNumber", SqlDbType.Int).Value = employeeIdNumber;
				return run(cmd);
			}
			catch (Exception ex)
			{
				throw new Exception($"Error en {procedure} {ex.Message}", ex);
			}
		}
	}
}
