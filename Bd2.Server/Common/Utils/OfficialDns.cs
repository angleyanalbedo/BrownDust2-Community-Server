using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Bd2.Server.Common.Utils;

public static class OfficialDns
{
	private static readonly IPAddress[] FallbackIps =
	{
		IPAddress.Parse("57.182.202.109"),
		IPAddress.Parse("13.196.107.81")
	};

	private static readonly HttpClient Http = new(new SocketsHttpHandler
	{
		ConnectTimeout = TimeSpan.FromSeconds(10),
		SslOptions = new SslClientAuthenticationOptions
		{
			RemoteCertificateValidationCallback = (_, _, _, _) => true
		},
		ConnectCallback = ConnectPreservingSniAsync
	})
	{
		Timeout = TimeSpan.FromSeconds(20)
	};

	public static HttpClient Client => Http;

	private static async Task<IPAddress[]> ResolveCandidatesAsync(string host)
	{
		var list = new List<IPAddress>();
		try
		{
			var entries = await Dns.GetHostAddressesAsync(host);
			foreach (var ip in entries)
			{
				if (!IPAddress.IsLoopback(ip) && !list.Contains(ip))
					list.Add(ip);
			}
		}
		catch { }

		foreach (var fb in FallbackIps)
		{
			if (!list.Contains(fb))
				list.Add(fb);
		}
		return list.ToArray();
	}

	private static async ValueTask<Stream> ConnectPreservingSniAsync(SocketsHttpConnectionContext context, CancellationToken ct)
	{
		var candidates = await ResolveCandidatesAsync(context.DnsEndPoint.Host);
		Exception lastError = null;
		foreach (var ip in candidates)
		{
			var socket = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
			{
				NoDelay = true
			};
			try
			{
				await socket.ConnectAsync(ip, context.DnsEndPoint.Port, ct);
				return new NetworkStream(socket, ownsSocket: true);
			}
			catch (Exception ex)
			{
				socket.Dispose();
				lastError = ex;
			}
		}
		throw lastError ?? new SocketException((int)SocketError.HostNotFound);
	}

	public static async Task<IPAddress> ResolveAsync(string host)
	{
		var candidates = await ResolveCandidatesAsync(host);
		return candidates.Length > 0 ? candidates[0] : FallbackIps[0];
	}

	public static Task<HttpResponseMessage> GetAsync(string url)
	{
		return Http.GetAsync(url);
	}

	public static Task<HttpResponseMessage> SendAsync(HttpRequestMessage msg)
	{
		return Http.SendAsync(msg);
	}
}