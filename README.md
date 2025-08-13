# ASP.NET Clean Architecture Sign In/Sign Up Backend API

A backend API following best practices for user authentication (sign up, sign in, password management, profile, and Google OAuth) built in C# using ASP.NET Core and Clean Architecture principles. This project is organized into **5 distinct layers** for maximum maintainability, testability, and scalability. It also utilizes Refresh Tokens for secure session management and JWT for authentication.

---

## Table of Contents
- Architecture Overview
- Layer Explanations
- API Endpoints
- Request/Response Data
- Authentication Flow
- Authentication and Token Lifecycle
- Setup & Running Locally
- Environment Variables
- Troubleshooting
- Important Notes

---

## Architecture Overview

This project follows the **Clean Architecture** pattern, separating concerns into five layers:

1. **Presentation Layer** (API)
2. **Application Layer**
3. **Domain Layer**
4. **Infrastructure Layer**
5. **Common Operations Layer**

Each layer has a clear responsibility and communicates only with adjacent layers.

---

## Layer Explanations

### 1. Presentation Layer (API)
- **Location:** `AuthApp/`
- **Purpose:** Exposes RESTful endpoints, handles HTTP requests/responses, authentication middleware, and error handling.
- **Contains:** Controllers (e.g., `AuthController`, `UserController`), Middlewares, Dependency Injection setup.

### 2. Application Layer
- **Location:** `Application/`
- **Purpose:** Contains business logic, use cases, service interfaces, DTOs (Data Transfer Objects), View Models, and mappers.
- **Contains:** Service interfaces (e.g., `IAuthService`, `IUserService`), DTOs, Mappers.

### 3. Domain Layer
- **Location:** `Domain/`
- **Purpose:** Defines core business entities, domain models, and business rules. No dependencies on other layers.
- **Contains:** Entity classes, value objects, enums.

### 4. Infrastructure Layer
- **Location:** `Infrastructure/`
- **Purpose:** Implements data access, external service integrations, and persistence (e.g., EF Core, email, file storage).
- **Contains:** Database context, repositories, third-party service like JWT token and Wasabi implementations.

### 5. Common Operations Layer
- **Location:** `CommonOperations/`
- **Purpose:** Shared utilities, constants, encryption, and helper methods used across layers.
- **Contains:** Constants, encryption helpers, enums, shared methods.

---

## API Endpoints

### Auth Endpoints (`/api/auth`)
| Method | Route                | Description                        |
|--------|---------------------|------------------------------------|
| POST   | `/signup`           | Register new user                  |
| POST   | `/signin`           | User login                         |
| POST   | `/signout`          | Logout (invalidate refresh token)  |
| POST   | `/verify-otp`       | Verify email with OTP              |
| POST   | `/resend-otp`       | Resend OTP to email                |
| POST   | `/forgot-password`  | Send OTP for password reset        |
| POST   | `/reset-password`   | Reset password with OTP            |
| POST   | `/refresh`          | Refresh access token               |
| GET    | `/google/login`     | Google OAuth login URL             |
| POST   | `/google/callback`  | Google OAuth callback              |

### User Endpoints (`/api/user`)
| Method | Route                    | Description                        |
|--------|-------------------------|------------------------------------|
| GET    | `/`                     | Get current user info              |
| GET    | `/get-profile-image`    | Get user's profile image           |
| POST   | `/change-password`      | Change password                    |
| POST   | `/save-profile-image`   | Upload profile image (Base64)      |
| PATCH  | `/update-user-profile`  | Update username/profile image      |
| PUT    | `/update-user`          | Update all user details            |
| DELETE | `/delete-account`       | Delete user account                |

---

## Request/Response Data

### Auth Endpoints
- **SignUp** (`/signup`):
	- **Request:** `{ username, email, password }`
	- **Response:** `{ statusCode, data, errorMessage }`
- **SignIn** (`/signin`):
	- **Request:** `{ email, password }`
	- **Response:** `{ statusCode, user data + tokens, errorMessage }`
- **Refresh:**
	- **Request:** `{ refreshToken }`
	- **Response:** `{ statusCode, message }`
- **Verify/Resend OTP:**
	- **Request:** `{ email, otp }` or `{ email }`
	- **Response:** `{ statusCode, message }`
- **Forgot/Reset Password:**
	- **Request:** `{ email }` or `{ email, password, otp }`
	- **Response:** `{ statusCode, message }`
- **Google OAuth:**
	- **Login:** Returns Google login URL
	- **Callback:** Handles Google login/signup

### User Endpoints
	Headers: `Authorization: Bearer <accessToken>`
- **GetUser:**
	- **Response:** `{ statusCode, data (user), errorMessage }`
- **ChangePassword:**
	- **Request:** `{ oldPassword, newPassword }`
	- **Response:** `{ statusCode, message }`
- **SaveProfileImage:**
	- **Request:** `{ base64Image }`
	- **Response:** `{ statusCode, message }`
- **UpdateUserProfile:**
	- **Request:** `multipart/form-data` with `username` and/or `image`
	- **Response:** `{ statusCode, message }`
- **UpdateUser:**
	- **Request:** `{ username, email, password }`
	- **Response:** `{ statusCode, message }`
- **DeleteAccount:**
	- **Headers:** `Authorization: Bearer <token>`
	- **Response:** `{ statusCode, message }`
- **Sign Out:**
	- **Response:** `{ statusCode, message }`
---

## Authentication Flow

1. **Sign Up:** User registers with username, email, and password. Receives OTP on email.
2. **Resend OTP:** User requests a new OTP to be sent to their email if they were unable to use previous one for some reason.
3. **Verify OTP:** User verifies email with OTP. Account is activated.
4. **Sign In:** User logs in with email and password. Receives JWT access and refresh tokens.
5. **Token Usage:** Access token is used for authenticated requests. Refresh token can renew access token.
6. **Password Management:** Forgot/reset password via OTP to email.
7. **Profile Management:** User can update profile, change password, upload profile image.
8. **Google OAuth:** User can sign in/up using Google. Callback handles token exchange and user creation/login.

---

## Authentication and Token Lifecycle

This API uses short-lived access tokens and longer-lived refresh tokens to provide a seamless, secure session experience.

- Access Token
  - Lifetime: 15 minutes
  - Purpose: Sent with each request to authenticate the user
  - Location: Client stores it (e.g., memory/localStorage) and sends it in the Authorization header

- Refresh Token
  - Lifetime: 15 days
  - Purpose: Allows the server to rotate and return a new access token (and refresh token) without forcing the user to sign in again
  - Location: Stored server-side in the database (mapped to the user), and also returned to the client on sign-in

On successful sign-in, the response includes:
- data.accessToken
- data.refreshToken
- data.user

The client should store the tokens and include the access token on subsequent requests.

### How token rotation works (AuthMiddleware)

The AuthMiddleware validates tokens and rotates them when needed. It also short-circuits public auth routes.

1) Requests hitting public auth routes (signin, signup, verify-otp, resend-otp, forgot-password, reset-password, refresh, google/login, google/callback) go through without token checks.

2) For all other routes:
   - If the access token is present, valid, and not expired:
     - The request proceeds. No token changes.
   - If the access token is expired:
     - The server checks the user’s refresh token in the database.
     - If the refresh token is valid:
       - The server rotates tokens and attaches:
         - X-New-Access-Token in the response headers
         - X-New-Refresh-Token in the response headers
       - The request still returns the originally requested resource (status 200 or relevant success status).
       - The client should read these headers and update its stored tokens.
     - If the refresh token is invalid/expired:
       - Returns 401 with body:
         - { "statusCode": 401, "errorMessage": "Session expired. Please login again." }
       - The client should clear stored tokens and redirect to sign-in.

3) If no Authorization header or malformed Bearer token is provided for protected routes:
   - Returns 401 with body:
     - { "statusCode": 401, "errorMessage": "Missing or malformed authorization header." }
   - The client should handle this by either prompting a sign-in or ignoring on public pages.

### Required client behavior

- Send Authorization header on protected requests:
  - Authorization: Bearer <accessToken>

- Capture rotated tokens from headers on every successful response:
  - X-New-Access-Token
  - X-New-Refresh-Token
  - If present, update stored tokens immediately.

- Handle session expiry:
  - On 401 with "Session expired. Please login again.":
    - Clear tokens from storage.
    - Redirect the user to the sign-in page.

- Avoid logging out on public auth routes:
  - 401 responses on /api/auth/* routes should not trigger a global logout.

- CORS note (if calling across origins instead of using a dev proxy):
  - The API exposes the token rotation headers via Access-Control-Expose-Headers:
    - X-New-Access-Token, X-New-Refresh-Token
  - Ensure your client is allowed by the server’s CORS policy (origin, credentials, headers).

### Example flows

- Normal request (valid access token)
  - Request: GET /api/user with Authorization: Bearer <valid-access>
  - Response: 200 OK, no rotation headers

- Access token expired, refresh token valid
  - Request: GET /api/user with Authorization: Bearer <expired-access>
  - Middleware validates refresh token, rotates tokens
  - Response: 200 OK with headers:
    - X-New-Access-Token: eyJhbGciOi…
    - X-New-Refresh-Token: db6ebd9e-...
  - Client must update stored tokens from these headers

- Both access and refresh tokens expired
  - Request: GET /api/user with Authorization: Bearer <expired-access>
  - Middleware finds refresh token invalid/expired
  - Response: 401 Unauthorized with body:
    - { "statusCode": 401, "errorMessage": "Session expired. Please login again." }
  - Client clears tokens and navigates to sign-in

### Reference snippets

- Sign-in response (example)
```json
{
  "statusCode": 200,
  "responseMessage": "Login Successful",
  "data": {
    "accessToken": "eyJhbGciOi...",
    "refreshToken": "db6ebd9e-...",
    "userID": "…",
    "username": "…",
    "email": "…"
    
  }
}
```

- Rotated tokens on any response (example)
  - Headers:
    - X-New-Access-Token: eyJhbGciOi…
    - X-New-Refresh-Token: f9d6c71f-82c9...

- Expired session response (example)
```json
{
  "statusCode": 401,
  "responseMessage": "",
  "errorMessage": "Session expired. Please login again.",
  "data": null
}
```

### Notes

Frontend implementation for React.js and Angular.js utilizing this flow:

- React.js: [GitHub Repository](https://github.com/mb0227/react-auth-app)
- Angular.js: [GitHub Repository](https://github.com/mb0227/angular-auth-app)

---

## Setup & Running Locally

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- SQL Server (or change DB provider in `appsettings.json`)
- (Optional) Postman or similar tool for API testing

### 1. Clone the Repository
```sh
git clone https://github.com/mb0227/aspnet-auth-clean-architecture.git
```

### 2. Configure Environment
- Set up `AuthApp/appsettings.json`:
	- Connection string for Database
	- SMTP Credentials for OTP 
	- JWT secret keys
	- Google OAuth credentials (if using Google login)
	- Wasabi S3 credentials (if using Wasabi for file storage)

### 3. Restore Dependencies
```sh
dotnet restore
```

### 4. Apply Migrations
```sh
dotnet ef database update --project Infrastructure --startup-project AuthApp
```

If you face this error:

```
Could not execute because the specified command or file was not found.
Possible reasons for this include:
  * You misspelled a built-in dotnet command.
  * You intended to execute a .NET program, but dotnet-ef does not exist.
  * You intended to run a global tool, but a dotnet-prefixed executable with this name could not be found on the PATH.
```

Then First install dotnet ef:

```sh
dotnet tool install --global dotnet-ef
```

Re-run the migration command:

```sh
dotnet ef database update --project Infrastructure --startup-project AuthApp
```

Set up procedures and you are good to go!

### 5. Configure Database 

To configure database using SSMS: 
1. Open SQL Server Management Studio (SSMS).
2. Connect to your SQL Server instance.
3. Create a new database `AuthApp`.
4. Apply migrations to create the database schema. You can do it by opening Package Manager Console in Visual Studio and running the commands:
```sh
Add-Migration InitialCreate -Project Infrastructure
Update-Database -Project Infrastructure 
```
5. After migrations, reopen SSMS and verify the database schema. 

For Stored Procedures:

```sql
USE [AuthApp]
GO
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_GetUser] @Email nvarchar(100), @Password nvarchar(100)
AS
    SELECT U.UserID, U.Username, U.Email, U.IsActive, U.IsDeleted, U.ProfileImage
    FROM Users AS U
	WHERE U.Email = @Email AND U.Password = @Password

```

```sql
USE [AuthApp]
GO
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[SP_GetUserDetails] @UserID UNIQUEIDENTIFIER, @Email nvarchar(100)
AS
    SELECT U.UserID, U.Username, U.Email, U.IsActive, U.IsDeleted, U.ProfileImage
    FROM Users AS U
	WHERE U.Email = @Email OR U.UserID = @UserID
```

### (Optional)
To use Sign in with Google, follow these steps:

1. Create a Google Cloud project and enable the Google+API.
2. Create OAuth 2.0 credentials (Client ID and Client Secret).
3. Configure the redirect URI in Google Cloud Console.
4. Update `appsettings.json` with Google OAuth credentials.
5. Implement Google sign-in logic in your frontend application.

To use Wasabi for file storage, follow these steps:

1. Create a Wasabi account and bucket.
2. Obtain your Wasabi Access Key and Secret Key.
3. Update `appsettings.json` with Wasabi credentials.
4. Implement file upload/download logic in your application.

### 6. Run the API
```sh
dotnet run --project AuthApp
```

Or Simply, run using Visual Studio.

API will be available at `https://localhost:5261`.

### 7. Test Endpoints
- Use Postman, Swagger, or any HTTP client to test endpoints as described above. Swagger is recommended for ease. 

I have made a collection on Postman as well:
[Collection Link](https://www.postman.com/maintenance-geoscientist-85921406/workspace/auth-app/collection/40985709-1c967950-4f0d-43e9-b8bd-129357c0d9a4?action=share&creator=40985709)

---

## Environment Variables
- `ConnectionStrings:ConnectionString` - SQL Server connection string
- `Jwt:Key` - Secret key for JWT
- `Jwt:Issuer` - JWT issuer
- `GoogleAuth:ClientId`, `GoogleAuth:ClientSecret`, `GoogleAuth:RedirectUri` - Google OAuth

---

## Troubleshooting
- **DB connection errors:** Check connection string and DB server status.
- **JWT errors:** Ensure secret key and issuer are set correctly.
- **Google OAuth:** Make sure credentials and redirect URI match Google Console settings.

---

## Important Notes:
- You can update schema as you see fit, for example removing profile image from User table. Don't forget to run migrations after making changes. 
- In my demos using React and Angular, I stored the Access Token and Refresh Token in Local storage which is not recommended becuase of security reasons. So, store them somewhere safer like HttpOnly cookies for Refresh Token and Keeping in memory for Access Token.
- The approach I used, “returning new tokens in response headers” might not be suitable for all scenarios, that is why I also added a /api/auth/refresh endpoint. So, you can remove Auth Middleware altogether if you want to use that.
- Must update `appsettings.json` with your configurations. For example it allows for 4200 (angular), 5173 (react) default ports as of now. If you are doing frontend in a different framework, make sure to add its port there. Also, add Encryption Keys, Connection Strings, and any other relevant settings.
- You can update Expiry time for Access Token, Refresh Token, and OTP aswell in `appsettings.json`.
- Validate user input on client side.

## Credits
- Built with ASP.NET Core, Clean Architecture, and Entity Framework Core.
- Author and Developer: Bilal Yaseen

---

## License

MIT

---

For questions or contributions, please open an issue or pull request.
