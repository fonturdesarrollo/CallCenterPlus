using CallCenterPlus.Core.Data;
using CallCenterPlus.Models;
using Microsoft.Data.SqlClient;
using System.Data;

namespace CallCenterPlus.Core
{
	// Single-row WorkSchedule table (see sql/002_WorkSchedule.sql).
	public class WorkSchedules : IWorkSchedules
	{
		private readonly ISqlConnectionFactory _connectionFactory;

		public WorkSchedules(ISqlConnectionFactory connectionFactory)
		{
			_connectionFactory = connectionFactory;
		}

		public WorkSchedule? Get()
		{
			try
			{
				using SqlConnection connection = _connectionFactory.CreateConnection();
				connection.Open();

				SqlCommand cmd = new("WorkSchedule_Get", connection)
				{
					CommandType = CommandType.StoredProcedure
				};

				using SqlDataReader reader = cmd.ExecuteReader();
				if (!reader.Read())
				{
					return null;
				}

				var schedule = new WorkSchedule
				{
					StartTime = reader.GetTimeSpan(reader.GetOrdinal("WorkdayStart")),
					EndTime = reader.GetTimeSpan(reader.GetOrdinal("WorkdayEnd")),
				};

				foreach (var day in WorkSchedule.WeekOrder)
				{
					if (reader.GetBoolean(reader.GetOrdinal(day.ToString())))
					{
						schedule.WorkingDays.Add(day);
					}
				}

				return schedule;
			}
			catch (Exception ex)
			{
				throw new Exception("Error al obtener el horario laboral", ex);
			}
		}

		public void Save(WorkSchedule schedule)
		{
			try
			{
				using SqlConnection connection = _connectionFactory.CreateConnection();
				connection.Open();

				SqlCommand cmd = new("WorkSchedule_Update", connection)
				{
					CommandType = CommandType.StoredProcedure
				};

				cmd.Parameters.Add("@WorkdayStart", SqlDbType.Time).Value = schedule.StartTime;
				cmd.Parameters.Add("@WorkdayEnd", SqlDbType.Time).Value = schedule.EndTime;
				foreach (var day in WorkSchedule.WeekOrder)
				{
					cmd.Parameters.Add($"@{day}", SqlDbType.Bit).Value = schedule.IsWorkingDay(day);
				}

				cmd.ExecuteNonQuery();
			}
			catch (Exception ex)
			{
				throw new Exception("Error al guardar el horario laboral", ex);
			}
		}
	}
}
