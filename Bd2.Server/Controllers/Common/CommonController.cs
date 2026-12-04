using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Bd2.Server.Common;
using Bd2.Server.Common.Proto.Net;
using Bd2.Server.Common.Utils;
using Bd2.Server.DAO.Account;
using Bd2.Server.Model.Game;
using Google.Protobuf;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SqlSugar;

namespace Bd2.Server.Controllers.Common;

[ApiController]
[Route("[controller]")]
public class CommonController : ControllerBase
{
	private readonly ILogger<CommonController> _logger;
	private readonly ISqlSugarClient _db;

	public CommonController(ILogger<CommonController> logger, ISqlSugarClient db)
	{
		_logger = logger;
		_db = db;
	}

	[HttpPost("~/StateCheckInfoJson")]
	[HttpPost("StateCheckInfoJson")]
	public Dictionary<string, object> StateCheckInfoJson()
	{
		_logger.LogInformation("StateCheckInfoJson called");
		return new Dictionary<string, object>
		{
			{ "country", "CN" },
			{ "errorType", 0 },
			{ "errorMessage", "" }
		};
	}

	[HttpPost("~/api/accounts/v3/weblogin/login/webtoken")]
	public Dictionary<string, object> GetWebToken([FromForm] string neon_web_token)
	{
		if (string.IsNullOrWhiteSpace(neon_web_token))
		{
			return new Dictionary<string, object> { { "result_code", "999" }, { "result_msg", "INVALID_TOKEN" } };
		}

		string text;
		string[] array;
		try
		{
			text = Encoding.UTF8.GetString(Convert.FromBase64String(neon_web_token));
			array = text.Split("|", StringSplitOptions.None);
		}
		catch (FormatException)
		{
			return new Dictionary<string, object> { { "result_code", "999" }, { "result_msg", "INVALID_TOKEN" } };
		}
		if (array.Length != 6 || !int.TryParse(array[0], out var memberId) || AesUtils.Sha1Hash(array[0] + array[5]) != array[4])
		{
			return new Dictionary<string, object> { { "result_code", "999" }, { "result_msg", "INVALID_TOKEN" } };
		}

		_logger.LogInformation("GetWebToken: member_id={MemberId}", memberId);
		WebToken webToken = new WebToken();
		Member member = new Member
		{
			member_id = memberId
		};
		webToken.access_token = text;
		webToken.member = member;
		return new Dictionary<string, object>
		{
			{ "result_code", "000" },
			{ "result_msg", "API_OK" },
			{ "value", webToken }
		};
	}

	[HttpPost("~/api/gpg/check/user")]
	public Dictionary<string, object> CheckUser()
	{
		_logger.LogInformation("CheckUser called");
		return new Dictionary<string, object>
		{
			{ "result_code", "000" },
			{ "result_msg", "API_OK" },
			{ "value", false }
		};
	}

	[HttpPost("~/api/accounts/v3/weblogin/sendAuthEmail")]
	public async Task<IActionResult> SendAuthEmail([FromForm] string email, [FromForm] string lang, [FromForm] int app_id)
	{
		email = email.Trim().ToLowerInvariant();
		_logger.LogInformation("SendAuthEmail: email={Email}, lang={Lang}, app_id={AppId}", email, lang, app_id);

		try
		{
			var dbMain = ((SqlSugarScope)_db).GetConnectionScope("main");
			_logger.LogInformation("Got Main connection scope");

			var existing = await dbMain.Queryable<NeonAccountDao>().SingleAsync(x => x.Email == email);
			if (existing == null)
			{
				await dbMain.Insertable(new NeonAccountDao
				{
					Email = email,
					CreateTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
				}).ExecuteCommandAsync();
			}

			return Content(
				JsonConvert.SerializeObject(new
				{
					result_code = "000",
					result_msg = "API_OK",
					value = "SUCCESS"
				}),
				"application/json",
				Encoding.UTF8);
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "SendAuthEmail failed");
			return Content(
				JsonConvert.SerializeObject(new
				{
					result_code = "999",
					result_msg = ex.Message
				}),
				"application/json",
				Encoding.UTF8);
		}
	}

	[HttpPost("~/api/accounts/v3/weblogin/login/emailpincode")]
	public async Task<IActionResult> EmailPinCodeLogin([FromForm] string email, [FromForm] string pin_number, [FromForm] int app_id)
	{
		_logger.LogInformation("EmailPinCodeLogin: email={Email}, pin={Pin}, app_id={AppId}", email, pin_number, app_id);

		try
		{
			var dbMain = ((SqlSugarScope)_db).GetConnectionScope("main");

			email = email.Trim().ToLowerInvariant();
			var account = await dbMain.Queryable<NeonAccountDao>().SingleAsync(x => x.Email == email);
			if (account == null)
			{
				account = new NeonAccountDao
				{
					Email = email,
					CreateTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
				};
				await dbMain.Insertable(account).ExecuteCommandAsync();
				account = await dbMain.Queryable<NeonAccountDao>().SingleAsync(x => x.Email == email);
			}

			// A Neon member id is the identity used by JoinUser/LoginUser as the game UID.
			// It must therefore be unique per email; a fixed value makes every account share one save.
			var memberId = (long)account.Uid;
			var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
			var hash = Bd2.Server.Common.Utils.AesUtils.Sha1Hash(memberId + ts);
			var accessToken = $"{memberId}|0|0|0|{hash}|{ts}";

			account.AccessToken = accessToken;
			account.MemberId = memberId;
			await dbMain.Updateable(account).ExecuteCommandAsync();

			_logger.LogInformation("Login success: member_id={MemberId}, email={Email}", memberId, email);

			return Content(
				JsonConvert.SerializeObject(new
				{
					result_code = "000",
					result_msg = "API_OK",
				value = new
				{
					member_id = memberId,
					access_token = accessToken,
					member = new
					{
						member_id = memberId,
						reg_path = "EMAIL",
						is_guest_login = false
					}
				}
				}),
				"application/json",
				Encoding.UTF8);
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "EmailPinCodeLogin failed");
			return Content(
				JsonConvert.SerializeObject(new
				{
					result_code = "999",
					result_msg = ex.Message
				}),
				"application/json",
				Encoding.UTF8);
		}
	}

	[HttpPost("~/api/accounts/v3/weblogin/autologin/email")]
	public IActionResult AutoLoginEmail()
	{
		var provider = Request.HasFormContentType ? Request.Form["provider"].ToString() : string.Empty;
		var accessToken = GetRequestAccessToken();
		_logger.LogInformation("AutoLoginEmail: provider={Provider}, hasAccessToken={HasAccessToken}", provider, !string.IsNullOrWhiteSpace(accessToken));
		return AutoLoginByAccessToken(accessToken, "AutoLoginEmail");
	}

	[HttpPost("~/api/accounts/v3/weblogin/autologin/gpg")]
	public IActionResult AutoLoginGpg()
	{
		var accessToken = GetRequestAccessToken();
		var hasToken = !string.IsNullOrWhiteSpace(accessToken);
		if (!hasToken)
		{
			var headerKeys = string.Join(",", Request.Headers.Keys);
			var formKeys = Request.HasFormContentType ? string.Join(",", Request.Form.Keys) : "(non-form)";
			_logger.LogInformation("AutoLoginGpg: no access_token found; headers=[{Headers}], form=[{Form}]", headerKeys, formKeys);
		}
		else
		{
			_logger.LogInformation("AutoLoginGpg: hasAccessToken=True");
		}
		return AutoLoginByAccessToken(accessToken, "AutoLoginGpg");
	}

	[HttpPost("~/message/token")]
	public IActionResult MessageToken()
	{
		_logger.LogInformation("MessageToken called");
		return Content(
			JsonConvert.SerializeObject(new
			{
				result_code = "000",
				result_msg = "API_OK",
				value = new { }
			}),
			"application/json",
			Encoding.UTF8);
	}

	[HttpPost("~/api/accounts/neo/autologin")]
	public IActionResult AutoLogin()
	{
		var accessToken = GetRequestAccessToken();
		_logger.LogInformation("AutoLogin: hasAccessToken={HasAccessToken}", !string.IsNullOrWhiteSpace(accessToken));
		return AutoLoginByAccessToken(accessToken, "AutoLogin");
	}

	private IActionResult AutoLoginByAccessToken(string accessToken, string source)
	{
		var dbMain = ((SqlSugarScope)_db).GetConnectionScope("main");
		// NeonHttp automatically sends the locally persisted neon_access_token as a
		// form field.  That token, not provider=EMAIL, identifies the previous account.
		var account = string.IsNullOrWhiteSpace(accessToken)
			? null
			: dbMain.Queryable<NeonAccountDao>().Single(x => x.AccessToken == accessToken);

		if (account == null)
		{
			_logger.LogWarning("{Source}: persisted token does not match a local account", source);
			return Content(
				JsonConvert.SerializeObject(new
				{
					result_code = "999",
					result_msg = "NO_SAVED_LOGIN"
				}),
				"application/json",
				Encoding.UTF8);
		}

		// Accounts created before unique member ids were implemented all contain
		// MemberId=1.  The saved token identifies the account safely, so migrate it
		// here and return a replacement token for the account's own game UID.
		if (account.MemberId != account.Uid)
		{
			account.MemberId = account.Uid;
			account.AccessToken = CreateAccessToken(account.MemberId);
			dbMain.Updateable(account).ExecuteCommand();
			_logger.LogInformation("{Source}: migrated legacy account {Email} to member_id={MemberId}", source, account.Email, account.MemberId);
		}
		_logger.LogInformation("{Source}: restored member_id={MemberId} for email={Email}", source, account.MemberId, account.Email);

		return Content(
			JsonConvert.SerializeObject(new
			{
				result_code = "000",
				result_msg = "API_OK",
				value = new
				{
					member_id = account.MemberId,
					access_token = account.AccessToken,
					unreg_status = "N",
					member = new
					{
						member_id = account.MemberId,
						crt_dt = account.CreateTime,
						reg_path = "EMAIL",
						reg_nation = "CN",
						is_guest_login = false
					}
				}
			}),
			"application/json",
			Encoding.UTF8);
	}

	private static string CreateAccessToken(long memberId)
	{
		var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
		return $"{memberId}|0|0|0|{AesUtils.Sha1Hash(memberId + timestamp)}|{timestamp}";
	}

	private string GetRequestAccessToken()
	{
		if (Request.HasFormContentType)
		{
			var formToken = Request.Form["access_token"].ToString();
			if (!string.IsNullOrWhiteSpace(formToken))
				return formToken.Trim();
		}

		var headerToken = Request.Headers["access_token"].ToString();
		if (!string.IsNullOrWhiteSpace(headerToken))
			return headerToken.Trim();

		var authHeader = Request.Headers["Authorization"].ToString();
		if (!string.IsNullOrWhiteSpace(authHeader))
		{
			if (authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
				authHeader = authHeader.Substring("Bearer ".Length);
			if (!string.IsNullOrWhiteSpace(authHeader))
				return authHeader.Trim();
		}

		var queryToken = Request.Query["access_token"].ToString();
		return !string.IsNullOrWhiteSpace(queryToken) ? queryToken.Trim() : string.Empty;
	}

	[HttpPost("~/api/members/analytics")]
	public IActionResult Analytics()
	{
		return Content(
			JsonConvert.SerializeObject(new
			{
				result_code = "000",
				result_msg = "API_OK",
				value = true
			}),
			"application/json",
			Encoding.UTF8);
	}

	[HttpPost("~/api/eula/{id}/agree")]
	public IActionResult EulaAgree(int id)
	{
		_logger.LogInformation("EulaAgree: id={Id}", id);
		return Content(
			JsonConvert.SerializeObject(new
			{
				result_code = "000",
				result_msg = "API_OK",
				value = true
			}),
			"application/json",
			Encoding.UTF8);
	}

	[HttpPut("~/MaintenanceInfo")]
	[HttpPut("MaintenanceInfo")]
	public IActionResult MaintenanceInfo()
	{
		var resp = new MaintenanceInfoResponse
		{
			MarketInfo = new Bd2.Server.Common.Proto.Net.MaintenanceInfo
			{
				MarketType = 4,
				Version = "2.40.16",
				BundleVersion = "20261202213817",
				IsBundleUpdate = false,
				MaintenanceType = 0,
				Date = "2023-09-18 00-00-00",
				UseDsa = 1,
				MaintenanceUrl = "http://mwe.dq.pmang.com/:brown_Event/maintenance?e=900&market_type=*",
				DownloadUrl = "https://www.browndust2.com/",
				BundleVersionSd = "1.0.0"
			},
			ServerConnectInfo = "https://mt.bd2.pmang.cloud/",
			ConnectType = 0
		};
		var bindIp = AppSettings.app("BindAddress");
		if (string.IsNullOrWhiteSpace(bindIp)) bindIp = "127.0.0.1";
		var bytes = resp.ToByteArray();
		_logger.LogInformation("MaintenanceInfo served locally ({Len}B)", bytes.Length);
		return Content(
			JsonConvert.SerializeObject(new
			{
				errorType = 0,
				errorMessage = "",
				length = bytes.Length,
				data = Convert.ToBase64String(bytes),
				ip = bindIp
			}),
			"application/json",
			Encoding.UTF8);
	}

	[HttpPut("~/ServerInfo")]
	[HttpPut("ServerInfo")]
	public IActionResult ServerInfo()
	{
		var gameServer = AppSettings.app("GameServer").TrimEnd('/') + "/Game/";
		var serverInfo = new ServerInfoResponse();
		serverInfo.InfoList.Add(new ServerInfoResponse.Types.ServerInfo
		{
			Region = 0,
			GameServerInfo = gameServer,
			CdnInfo = "https://dl.bd2.pmang.cloud/ServerData",
			OpenFlag = 0,
			LogServerInfo = "https://loki.bd2.pmang.cloud/loki/api/v1/push",
			CharServerInfo = "chat.bd2.pmang.cloud:38501",
			CouponWebInfo = "https://redeem.bd2.pmang.cloud/bd2/index.html",
			GameDataInfo = "https://dl.bd2.pmang.cloud/GameData",
			GameDataVersion = "20261203184022"
		});
		var bindIp = AppSettings.app("BindAddress");
		if (string.IsNullOrWhiteSpace(bindIp)) bindIp = "127.0.0.1";
		var newBytes = serverInfo.ToByteArray();
		_logger.LogInformation("ServerInfo served locally -> {GameServer}", gameServer);
		return Content(
			JsonConvert.SerializeObject(new
			{
				errorType = 0,
				errorMessage = "",
				length = newBytes.Length,
				data = Convert.ToBase64String(newBytes),
				ip = bindIp
			}),
			"application/json",
			Encoding.UTF8);
	}

	[HttpPost("~/api/gpg/price/localization")]
	public Dictionary<string, object> GetPriceLocalization()
	{
		_logger.LogInformation("GetPriceLocalization called");
		return new Dictionary<string, object>
		{
			{ "result_code", "000" },
			{ "result_msg", "API_OK" },
			{ "value", new { skus = new object() } }
		};
	}

	[HttpPost("~/api/billing/v2/xsolla/auth")]
	public IActionResult XsollaAuth()
	{
		_logger.LogInformation("XsollaAuth called");
		var token = Guid.NewGuid().ToString("N");
		return Content(
			JsonConvert.SerializeObject(new
			{
				result_code = "000",
				result_msg = "API_OK",
				value = new
				{
					token = token,
					expires_in = 3600
				}
			}),
			"application/json",
			Encoding.UTF8);
	}

	[HttpPost("~/api/billing/mycard/check/mycard/nation")]
	public IActionResult MyCardNation()
	{
		// NeonPurchaseXsolla.FetchLocaleAsync only reads value.paymentNation and
		// maps it to a locale. Local servers do not provide real MyCard billing.
		_logger.LogInformation("MyCardNation called");
		return Content(
			JsonConvert.SerializeObject(new
			{
				result_code = "000",
				result_msg = "API_OK",
				value = new { paymentNation = "US" }
			}),
			"application/json",
			Encoding.UTF8);
	}
}
