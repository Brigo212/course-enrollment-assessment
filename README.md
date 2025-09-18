Course Enrollment (Blazor WASM + ASP.NET Core)

= Overview
This is a Blazor WebAssembly application for course enrollment with a secure ASP.NET Core Web API backend.  
It was built as part of the practical assessment.

= Features
- Student registration and login (JWT authentication)
- View available courses
- Enroll in multiple courses
- View enrolled courses
- Deregister from courses
- Backend with in-memory EF Core DB
- JWT-based authentication secures all data
- Swagger UI for testing APIs

= Authentication & Authorization
- Backend: Protected endpoints require `[Authorize]`. Data cannot be accessed without a valid JWT.
- Frontend: Uses a custom `JwtAuthStateProvider` and `Blazored.LocalStorage` to store JWT and attach it to every request.
- Pages check login state via API calls (`Api.Me()`), showing a friendly "Please log in" message when anonymous.
- This ensures the data is secure while the UI remains stable (no unhandled errors on logout).

= How to Run
1. Clone this repository:
   ```bash
   git clone <your-repo-link>
   cd CourseEnrollment