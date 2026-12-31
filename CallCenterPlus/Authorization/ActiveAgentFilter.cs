using CallCenterPlus.Core;
using CallCenterPlus.Extensions;
using CallCenterPlus.Models;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CallCenterPlus.Authorization;

// Runs before every action: an agent deactivated or blocked while signed in
// loses the session on their next request, and each controller then sends them
// to the login as it does with anyone who isn't signed in.
public class ActiveAgentFilter : IAuthorizationFilter
{
	private const string SessionAgentKey = "CurrentAgent";

	private readonly ISecurity _security;
	private readonly ILogger<ActiveAgentFilter> _logger;

	public ActiveAgentFilter(ISecurity security, ILogger<ActiveAgentFilter> logger)
	{
		_security = security;
		_logger = logger;
	}

	public void OnAuthorization(AuthorizationFilterContext context)
	{
		var session = context.HttpContext.Session;
		var agent = session.GetObject<AgentUser>(SessionAgentKey);
		if (agent is null)
		{
			return;
		}

		try
		{
			if (!_security.IsUserActive(agent.SecurityUserId))
			{
				session.Remove(SessionAgentKey);
			}
		}
		catch (Exception ex)
		{
			// A database outage must not sign everyone out; the pages report it themselves.
			_logger.LogError(ex, "Error al verificar el estatus del usuario {SecurityUserId} (Security.IsUserActive)", agent.SecurityUserId);
		}
	}
}
