using System.ComponentModel.DataAnnotations;

namespace FinVault.Application.DTOs.AuthDtos;

public sealed class RegisterRequestDto
{
    [Required]
    [StringLength(50, MinimumLength = 3)]
    public string Username { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Phone]
    public string? PhoneNumber { get; set; }

    [Required]
    [MinLength(12)]
    public string Password { get; set; } = string.Empty;
}








//using System.ComponentModel.DataAnnotations;

//namespace FinVault.Application.DTOs.AuthDtos;

//public sealed class RegisterRequestDto
//{
//    [Required]
//    [StringLength(50, MinimumLength = 3)]
//    public string Username { get; set; } = string.Empty;

//    [Required]
//    [EmailAddress]
//    [StringLength(150)]
//    public string Email { get; set; } = string.Empty;

//    [Required]
//    [MinLength(12)]
//    public string Password { get; set; } = string.Empty;

//    [Required]
//    [StringLength(100)]
//    public string FirstName { get; set; } = string.Empty;

//    [Required]
//    [StringLength(100)]
//    public string LastName { get; set; } = string.Empty;
//}