using FinVault.Application.DTOs.AuthDtos;
using FinVault.Application.DTOs.UserDtos;
using FinVault.Application.Interfaces.Services;
using FinVault.Shared.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinVault.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ICurrentUserService _currentUserService;

    private const string RefreshTokenCookieName = "FinVault.RefreshToken";

    public AuthController(
        IAuthService authService,
        ICurrentUserService currentUserService)
    {
        _authService = authService;
        _currentUserService = currentUserService;
    }

    // =========================================================
    // LOGIN
    // =========================================================

    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequestDto request,
        CancellationToken cancellationToken)
    {
        var response = await _authService.LoginAsync(
            request,
            GetIpAddress(),
            Request.Headers["User-Agent"].ToString(),
            GetDeviceName(),
            cancellationToken);

        if (response is null)
        {
            return Unauthorized(ApiResponse<AuthResponseDto>.FailureResponse(
                "Invalid credentials or account unavailable.",
                StatusCodes.Status401Unauthorized,
                traceId: HttpContext.TraceIdentifier));
        }

        // Store the refresh token in an HttpOnly cookie.
        SetRefreshTokenCookie(
            response.RefreshToken,
            response.RefreshTokenExpiresAtUtc);

        // Return the access token without exposing the refresh token.
        var responseData = CreateSafeAuthResponse(response);

        return Ok(ApiResponse<AuthResponseDto>.SuccessResponse(
            responseData,
            "Login successful.",
            StatusCodes.Status200OK));
    }

    // =========================================================
    // REFRESH TOKEN
    // =========================================================

    [AllowAnonymous]
    [HttpPost("refresh")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refresh(
        CancellationToken cancellationToken)
    {
        // Read the refresh token from the HttpOnly cookie.
        var refreshToken = Request.Cookies[RefreshTokenCookieName];

        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return Unauthorized(ApiResponse<AuthResponseDto>.FailureResponse(
                "Refresh token cookie is missing.",
                StatusCodes.Status401Unauthorized,
                traceId: HttpContext.TraceIdentifier));
        }

        var request = new RefreshTokenRequestDto
        {
            RefreshToken = refreshToken
        };

        var response = await _authService.RefreshAsync(
            request,
            GetIpAddress(),
            Request.Headers["User-Agent"].ToString(),
            GetDeviceName(),
            cancellationToken);

        if (response is null)
        {
            ClearRefreshTokenCookie();

            return Unauthorized(ApiResponse<AuthResponseDto>.FailureResponse(
                "Refresh token is invalid, expired or revoked.",
                StatusCodes.Status401Unauthorized,
                traceId: HttpContext.TraceIdentifier));
        }

        // Rotate the refresh token cookie.
        SetRefreshTokenCookie(
            response.RefreshToken,
            response.RefreshTokenExpiresAtUtc);

        var responseData = CreateSafeAuthResponse(response);

        return Ok(ApiResponse<AuthResponseDto>.SuccessResponse(
            responseData,
            "Token refreshed successfully.",
            StatusCodes.Status200OK));
    }

    // =========================================================
    // LOGOUT
    // =========================================================

    [Authorize]
    [HttpPost("logout")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(
        CancellationToken cancellationToken)
    {
        if (!_currentUserService.UserId.HasValue)
            return Unauthorized();

        // Read the refresh token from the HttpOnly cookie.
        var refreshToken = Request.Cookies[RefreshTokenCookieName];

        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            ClearRefreshTokenCookie();

            return Unauthorized(ApiResponse<object>.FailureResponse(
                "Refresh token cookie is missing.",
                StatusCodes.Status401Unauthorized,
                traceId: HttpContext.TraceIdentifier));
        }

        var request = new LogoutRequestDto
        {
            RefreshToken = refreshToken
        };

        var result = await _authService.LogoutAsync(
            request,
            _currentUserService.UserId.Value,
            GetIpAddress(),
            cancellationToken);

        if (!result)
        {
            ClearRefreshTokenCookie();

            return BadRequest(ApiResponse<object>.FailureResponse(
                "Unable to revoke the refresh token.",
                StatusCodes.Status400BadRequest,
                traceId: HttpContext.TraceIdentifier));
        }

        // Remove the refresh token cookie after successful logout.
        ClearRefreshTokenCookie();

        return Ok(ApiResponse<object>.SuccessResponse(
            null,
            "Logout successful.",
            StatusCodes.Status200OK));
    }

    // =========================================================
    // CHANGE PASSWORD
    // =========================================================

    [Authorize]
    [HttpPost("change-password")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!_currentUserService.UserId.HasValue)
            return Unauthorized();

        var result = await _authService.ChangePasswordAsync(
            request,
            _currentUserService.UserId.Value,
            cancellationToken);

        if (!result)
        {
            return BadRequest(ApiResponse<object>.FailureResponse(
                "Password change failed. Verify your current password and new password.",
                StatusCodes.Status400BadRequest,
                traceId: HttpContext.TraceIdentifier));
        }

        // Password change revokes existing refresh tokens.
        ClearRefreshTokenCookie();

        return Ok(ApiResponse<object>.SuccessResponse(
            null,
            "Password changed successfully. Existing refresh tokens have been revoked.",
            StatusCodes.Status200OK));
    }

    // =========================================================
    // REGISTER
    // =========================================================

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.RegisterAsync(
            request,
            cancellationToken);

        if (!result)
            return BadRequest("Registration failed.");

        return Ok("User registered successfully.");
    }

    // =========================================================
    // AUTH RESPONSE MAPPING
    // =========================================================

    private static AuthResponseDto CreateSafeAuthResponse(
        AuthResponseDto response)
    {
        // Create a new DTO because RefreshToken is init-only.
        return new AuthResponseDto
        {
            AccessToken = response.AccessToken,
            RefreshToken = string.Empty,
            AccessTokenExpiresAtUtc = response.AccessTokenExpiresAtUtc,
            RefreshTokenExpiresAtUtc = response.RefreshTokenExpiresAtUtc,
            UserId = response.UserId,
            Username = response.Username,
            Role = response.Role
        };
    }

    // =========================================================
    // REQUEST INFORMATION
    // =========================================================

    private string GetIpAddress()
    {
        return HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private string? GetDeviceName()
    {
        var deviceName = Request.Headers["X-Device-Name"].ToString();

        return string.IsNullOrWhiteSpace(deviceName)
            ? null
            : deviceName.Trim();
    }

    // =========================================================
    // REFRESH TOKEN COOKIE
    // =========================================================

    private void SetRefreshTokenCookie(
        string refreshToken,
        DateTime expiresAtUtc)
    {
        Response.Cookies.Append(
            RefreshTokenCookieName,
            refreshToken,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.None,
                Expires = new DateTimeOffset(expiresAtUtc),
                Path = "/api/Auth"
            });
    }

    private void ClearRefreshTokenCookie()
    {
        Response.Cookies.Delete(
            RefreshTokenCookieName,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.None,
                Path = "/api/Auth"
            });
    }
}