using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using Autofac.Extensions.DependencyInjection;
using Bd2.Server.Config;
using Bd2.Server.Filter;
using Bd2.Server.Common;
using Bd2.Server.Common.Utils;
using Bd2.Server.Model;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace Bd2.Server;

public class Program
{
	public static void Main(string[] args)
	{
		WebApplicationBuilder webApplicationBuilder = WebApplication.CreateBuilder(args);

		// Bind configured address & ports (defaults to Any:443 / Any:5000)
		var bindAddrStr = webApplicationBuilder.Configuration["BindAddress"];
		var bindIp = IPAddress.TryParse(bindAddrStr, out var parsedIp) ? parsedIp : IPAddress.Any;
		var httpsPort = int.TryParse(webApplicationBuilder.Configuration["HttpsPort"], out var parsedHttps) ? parsedHttps : 443;
		var httpPort = int.TryParse(webApplicationBuilder.Configuration["HttpPort"], out var parsedHttp) ? parsedHttp : 5000;
		var configCertPwd = webApplicationBuilder.Configuration["HttpsCertificatePassword"]
			?? webApplicationBuilder.Configuration["Kestrel:Endpoints:Https:Certificate:Password"];
		var certPassword = string.IsNullOrWhiteSpace(configCertPwd) || string.Equals(configCertPwd, "CHANGE_ME", StringComparison.Ordinal)
			? "bd2"
			: configCertPwd;
		var pfxPath = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "site.pfx");

		webApplicationBuilder.WebHost.ConfigureKestrel(serverOptions =>
		{
			if (System.IO.File.Exists(pfxPath))
			{
				serverOptions.Listen(bindIp, httpsPort, listenOptions =>
				{
					listenOptions.Protocols = HttpProtocols.Http1AndHttp2;
					listenOptions.UseHttps(pfxPath, certPassword);
				});
			}
			serverOptions.Listen(bindIp, httpPort, listenOptions =>
			{
				listenOptions.Protocols = HttpProtocols.Http1;
			});
		});
		webApplicationBuilder.Logging.ClearProviders();
		webApplicationBuilder.Logging.AddConsole();
		webApplicationBuilder.Logging.AddProvider(new SimpleFileLoggerProvider(
			Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs", "server.log")));
		webApplicationBuilder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
		webApplicationBuilder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(webApplicationBuilder.Environment.ContentRootPath, "keys")));
		webApplicationBuilder.Services.AddControllers(delegate(MvcOptions options)
		{
			options.InputFormatters.Add(new TextInputFormatter());
			options.Filters.Add<CustomerExceptionFilter>();
		});
		webApplicationBuilder.Services.AddRazorPages();
		webApplicationBuilder.Services.AddAuthentication("AdminCookie")
			.AddCookie("AdminCookie", options =>
			{
				options.LoginPath = "/Admin/Login";
				options.AccessDeniedPath = "/Admin/Login";
				options.Cookie.Name = "AdminAuth";
				options.ExpireTimeSpan = TimeSpan.FromHours(24);
			});
		webApplicationBuilder.Services.AddEndpointsApiExplorer();
		webApplicationBuilder.Services.AddSwaggerGen();
		webApplicationBuilder.Services.AddAutoMapperConfig();
		webApplicationBuilder.Services.AddSingleton(new AppSettings(webApplicationBuilder.Configuration));
		webApplicationBuilder.Services.AddJwtSetup();
		webApplicationBuilder.Services.AddSqlsugarSetup();
		webApplicationBuilder.Services.RegisterApiServices();
		webApplicationBuilder.Services.AddHostedService<EquipmentOptionService>();
		WebApplication webApplication = webApplicationBuilder.Build();
		if (webApplication.Environment.IsDevelopment())
		{
			webApplication.UseSwagger();
			webApplication.UseSwaggerUI();
		}
		webApplication.Use(async (context, next) =>
		{
			var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
			logger.LogInformation("=> {Method} {Path}", context.Request.Method, context.Request.Path);
			await next();
			if (context.Response.StatusCode == 404 && context.Request.Path.StartsWithSegments("/Game"))
			{
				logger.LogWarning("NOT IMPLEMENTED: {Method} {Path}", context.Request.Method, context.Request.Path);
				context.Response.StatusCode = 200;
				context.Response.ContentType = "application/json;charset=utf-8";
				var result = ResultUtil.CreateErrorResult(6);
				result.packetCode = 402;
				result.errorMessage = "当前无法使用该功能。";
				var json = JsonConvert.SerializeObject(result);
				await context.Response.WriteAsync(json);
			}
		});

		webApplication.UseAuthentication();
		webApplication.UseAuthorization();
		webApplication.UseDefaultFiles();
		webApplication.UseStaticFiles(new StaticFileOptions
		{
			ServeUnknownFileTypes = true,
			DefaultContentType = "binary/octet-stream"
		});
		webApplication.MapControllers();
		webApplication.MapRazorPages();

		webApplication.Run();
	}
}

internal sealed class SimpleFileLoggerProvider : ILoggerProvider
{
	private readonly string _logPath;
	private readonly object _lock = new();

	public SimpleFileLoggerProvider(string logPath)
	{
		_logPath = logPath;
		var dir = Path.GetDirectoryName(_logPath);
		if (!string.IsNullOrEmpty(dir))
			Directory.CreateDirectory(dir);
		if (File.Exists(_logPath) && new FileInfo(_logPath).Length > 5L * 1024 * 1024)
		{
			var prevPath = Path.Combine(dir ?? string.Empty, "server.prev.log");
			File.Move(_logPath, prevPath, overwrite: true);
		}
	}

	public ILogger CreateLogger(string categoryName) => new SimpleFileLogger(categoryName, _logPath, _lock);

	public void Dispose() { }

	private sealed class SimpleFileLogger : ILogger
	{
		private readonly string _category;
		private readonly string _logPath;
		private readonly object _lock;

		public SimpleFileLogger(string category, string logPath, object syncLock)
		{
			_category = category;
			_logPath = logPath;
			_lock = syncLock;
		}

		public IDisposable BeginScope<TState>(TState state) where TState : notnull => null!;

		public bool IsEnabled(LogLevel logLevel)
		{
			if (logLevel == LogLevel.None) return false;
			if (_category.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal))
				return logLevel >= LogLevel.Warning;
			return logLevel >= LogLevel.Information;
		}

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
		{
			if (!IsEnabled(logLevel)) return;
			var msg = formatter(state, exception);
			var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{logLevel}] {_category}: {msg}";
			if (exception != null)
				line += Environment.NewLine + exception;
			lock (_lock)
			{
				File.AppendAllText(_logPath, line + Environment.NewLine);
			}
		}
	}
}
