using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace CallCenterPlus.Core;

// Limits password guessing on the agents' login: besides the captcha, a user
// name is paused for a few minutes after several wrong passwords in a row,
// whatever IP they come from. Unknown user names are paused too, so the message
// doesn't reveal which ones exist. Kept in memory: a restart clears it.
public sealed class AgentLoginAttempts : LoginAttempts
{
	public const int MaxAttempts = 5;
	public const int PauseMinutes = 5;

	private readonly IMemoryCache _cache;
	private readonly object _lock = new();

	public AgentLoginAttempts(IMemoryCache cache, IOptions<ReCaptchaOptions> options)
		: base(cache, options, "AgentLoginFailedAttempts")
	{
		_cache = cache;
	}

	// Counts the attempt before the password is checked, so simultaneous requests
	// can't exceed the limit. Returns its number, or null while paused; attempts
	// made while paused don't extend the pause.
	public int? TryBegin(string userName)
	{
		lock (_lock)
		{
			var count = _cache.TryGetValue(UserCacheKey(userName), out int current) ? current : 0;
			if (count >= MaxAttempts)
			{
				return null;
			}

			_cache.Set(UserCacheKey(userName), count + 1, TimeSpan.FromMinutes(PauseMinutes));
			return count + 1;
		}
	}

	public void Clear(string userName)
	{
		lock (_lock)
		{
			_cache.Remove(UserCacheKey(userName));
		}
	}

	// SQL Server compares user names ignoring case and trailing spaces.
	private static string UserCacheKey(string userName) =>
		$"AgentLoginUser:{userName.Trim().ToUpperInvariant()}";
}
