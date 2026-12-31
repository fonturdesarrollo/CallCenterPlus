using CallCenterPlus.Extensions;
using CallCenterPlus.Models;

namespace CallCenterPlus.Core;

// Session of an employee on the request portal. It is often used from a
// borrowed computer or phone, so it closes sooner than the agents' session,
// which shares the same cookie and keeps the IdleTimeout set in Program.cs.
public static class EmployeeSession
{
	// When an open page signs the employee out (wwwroot/js/employee-session.js).
	public const int IdleMinutes = 10;

	// The page reports activity only every so often, so the server waits a bit
	// longer: it must never expire before the page itself does.
	private static readonly TimeSpan ServerIdleLimit = TimeSpan.FromMinutes(IdleMinutes + 1);

	private const string EmployeeKey = "CurrentEmployee";
	private const string PendingRequestKey = "PendingRequest";
	private const string LastActivityKey = "EmployeeLastActivity";

	public static void SignInEmployee(this ISession session, Employee employee)
	{
		session.SignOutEmployee();
		session.SetObject(EmployeeKey, employee);
		session.SetObject(LastActivityKey, DateTime.UtcNow);
	}

	// Returns the employee and counts the request as activity. When the session
	// was idle for too long it is closed and expired is true.
	public static Employee? GetActiveEmployee(this ISession session, out bool expired)
	{
		expired = false;

		var employee = session.GetObject<Employee>(EmployeeKey);
		if (employee is null)
		{
			return null;
		}

		var lastActivity = session.GetObject<DateTime?>(LastActivityKey);
		if (lastActivity is null || DateTime.UtcNow - lastActivity.Value > ServerIdleLimit)
		{
			session.SignOutEmployee();
			expired = true;
			return null;
		}

		session.SetObject(LastActivityKey, DateTime.UtcNow);
		return employee;
	}

	// Only the employee's own data: an agent signed in on the same browser stays in.
	public static void SignOutEmployee(this ISession session)
	{
		session.Remove(EmployeeKey);
		session.Remove(PendingRequestKey);
		session.Remove(LastActivityKey);
	}
}
