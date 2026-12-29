using CallCenterPlus.Core;
using CallCenterPlus.Core.Data;
using CallCenterPlus.Models;
using Microsoft.Data.SqlClient;
using System.Data;

namespace CallCenterPlus.Core
{
	public class Employees : IEmployees
	{

		private readonly ISqlConnectionFactory _connectionFactory;

		public Employees(ISqlConnectionFactory connectionFactory)
		{
			_connectionFactory = connectionFactory;
		}

		public List<EmployeeHireDate> GetHireDates(int employeeIdNumber)
		{
			try
			{
				using (SqlConnection sqlConnection = _connectionFactory.CreateConnection())
				{
					sqlConnection.Open();

					var employees = new List<EmployeeHireDate>();

					using SqlCommand cmd = new("SELECT * FROM Employee WHERE EmployeeIdNumber = @EmployeeIdNumber", sqlConnection);
					cmd.Parameters.Add("@EmployeeIdNumber", SqlDbType.Int).Value = employeeIdNumber;

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							Employee employee = new()
							{
								EmployeeId = (int)dr["EmployeeId"],
								EmployeeIdNumber = (int)dr["EmployeeIdNumber"],
								EmployeeName = (string)dr["EmployeeName"],
								JobTitle = (string)dr["JobTitle"],
								ManagementName = (string)dr["ManagementName"],
								ManagementDivisionName = (string)dr["ManagementDivisionName"],
								StateName = (string)dr["StateName"],
							};

							employees.Add(new EmployeeHireDate(employee,
								dr["HireDate"] is DateTime hireDate ? DateOnly.FromDateTime(hireDate) : null));
						}
					}

					return employees;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener los empleados {ex.Message}", ex);
			}
		}
	}
}
