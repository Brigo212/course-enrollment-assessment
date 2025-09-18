using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Blazored.LocalStorage;
using Microsoft.AspNetCore.Components.Authorization;

namespace Client.Services;

public class JwtAuthStateProvider : AuthenticationStateProvider
{
    private readonly HttpClient _http;
    private readonly ILocalStorageService _localStorage;

    public JwtAuthStateProvider(HttpClient http, ILocalStorageService localStorage)
    {
        _http = http;
        _localStorage = localStorage;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var savedToken = await _localStorage.GetItemAsync<string>("authToken");
        if (string.IsNullOrWhiteSpace(savedToken))
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));

        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", savedToken);

        var identity = new ClaimsIdentity(ParseClaims(savedToken), "jwt");
        return new AuthenticationState(new ClaimsPrincipal(identity));
    }

    public void NotifyUserAuthentication(string token)
    {
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var identity = new ClaimsIdentity(ParseClaims(token), "jwt");
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(new ClaimsPrincipal(identity))));
    }

    public void NotifyUserLogout()
    {
        _http.DefaultRequestHeaders.Authorization = null;
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()))));
    }

    private static IEnumerable<Claim> ParseClaims(string jwt)
    {
        var payload = jwt.Split('.')[1];
        var jsonBytes = ParseBase64WithoutPadding(payload);
        var dict = JsonSerializer.Deserialize<Dictionary<string, object>>(jsonBytes) ?? new();

        var claims = new List<Claim>();
        foreach (var kv in dict)
        {
            // Map common claim names
            if (kv.Key is "sub")
                claims.Add(new Claim(ClaimTypes.NameIdentifier, kv.Value?.ToString() ?? ""));
            else if (kv.Key is "email" or "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress")
                claims.Add(new Claim(ClaimTypes.Email, kv.Value?.ToString() ?? ""));
            else if (kv.Key is "name" or "unique_name")
                claims.Add(new Claim(ClaimTypes.Name, kv.Value?.ToString() ?? ""));
            else
                claims.Add(new Claim(kv.Key, kv.Value?.ToString() ?? ""));
        }
        return claims;
    }

    private static byte[] ParseBase64WithoutPadding(string base64)
    {
        switch (base64.Length % 4)
        {
            case 2: base64 += "=="; break;
            case 3: base64 += "="; break;
        }
        return Convert.FromBase64String(base64);
    }
}
