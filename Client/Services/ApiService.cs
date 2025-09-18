using System.Net.Http.Headers;
using System.Net.Http.Json;
using Blazored.LocalStorage;
using Shared;

namespace Client.Services;

public class ApiService
{
    private readonly HttpClient _http;
    private readonly ILocalStorageService _localStorage;

    public ApiService(HttpClient http, ILocalStorageService localStorage)
    {
        _http = http;
        _localStorage = localStorage;
    }

    private async Task EnsureAuthHeaderAsync()
    {
        var token = await _localStorage.GetItemAsync<string>("authToken");
        _http.DefaultRequestHeaders.Authorization =
            string.IsNullOrWhiteSpace(token) ? null : new AuthenticationHeaderValue("Bearer", token);
    }

    //Public endpoints
    public async Task<List<CourseDto>> AllCourses()
        => (await _http.GetFromJsonAsync<List<CourseDto>>("api/courses"))!;

    //Protected
    public async Task<StudentDto?> Me()
    {
        await EnsureAuthHeaderAsync();
        return await _http.GetFromJsonAsync<StudentDto>("api/me");
    }

    public async Task<List<CourseDto>> MyCourses()
    {
        await EnsureAuthHeaderAsync();
        return (await _http.GetFromJsonAsync<List<CourseDto>>("api/me/courses"))!;
    }

    public async Task<List<CourseDto>> AvailableCourses()
    {
        await EnsureAuthHeaderAsync();
        return (await _http.GetFromJsonAsync<List<CourseDto>>("api/me/available-courses"))!;
    }

    public async Task<bool> Enroll(int courseId)
    {
        await EnsureAuthHeaderAsync();
        var resp = await _http.PostAsync($"api/me/enroll/{courseId}", null);
        return resp.IsSuccessStatusCode;
    }

    public async Task<bool> Deregister(int courseId)
    {
        await EnsureAuthHeaderAsync();
        var resp = await _http.DeleteAsync($"api/me/enroll/{courseId}");
        return resp.IsSuccessStatusCode;
    }
}
