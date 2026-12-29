namespace CallCenterPlus.Models;

// HireDate is kept out of Employee because that one is stored in the session.
public record EmployeeHireDate(Employee Employee, DateOnly? HireDate);

public enum EmployeeLoginResult
{
    Valid,
    Invalid,
    Repeated, // right date, but it matches more than one row of Employee
    Locked,   // not even checked
}

// LockedUntil also comes with Invalid when it was the last attempt allowed.
public record EmployeeLoginOutcome(
    EmployeeLoginResult Result,
    Employee? Employee = null,
    DateTime? PreviousLogin = null,
    string? FailureReason = null,
    DateTime? LockedUntil = null,
    bool IsDailyLimit = false);
