using System.Net.Http.Json;
using Blazored.LocalStorage;
using Shared;

namespace Client.Services;

public class AuthService
{
    private readonly HttpClient _http;
    private readonly ILocalStorageService _localStorage;
    private readonly JwtAuthStateProvider _authProvider;

    public AuthService(HttpClient http, ILocalStorageService localStorage, JwtAuthStateProvider authProvider)
    {
        _http = http;
        _localStorage = localStorage;
        _authProvider = authProvider;
    }

    public async Task<bool> Register(RegisterRequest req)
    {
        var resp = await _http.PostAsJsonAsync("api/auth/register", req);
        return resp.IsSuccessStatusCode;
    }

    public async Task<bool> Login(LoginRequest req)
    {
        var resp = await _http.PostAsJsonAsync("api/auth/login", req);
        if (!resp.IsSuccessStatusCode) return false;

        var data = await resp.Content.ReadFromJsonAsync<AuthResponse>();
        if (data is null || string.IsNullOrWhiteSpace(data.Token)) return false;

        await _localStorage.SetItemAsync("authToken", data.Token);
        _authProvider.NotifyUserAuthentication(data.Token);
        return true;
    }

    public async Task Logout()
    {
        await _localStorage.RemoveItemAsync("authToken");
        _authProvider.NotifyUserLogout();
    }
}
