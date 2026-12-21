using Microsoft.AspNetCore.Identity;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;

namespace TripMateAI.Infrastructure.Auth;

/// <summary>ASP.NET Core Identity's PBKDF2 hasher (salted, versioned, upgradeable) behind our abstraction.</summary>
public sealed class IdentityPasswordHasher : Application.Interfaces.IPasswordHasher
{
    private readonly PasswordHasher<User> _inner = new();
    private static readonly User Placeholder = new("placeholder@example.invalid", "x", "p", "p");

    public string Hash(string password) => _inner.HashPassword(Placeholder, password);

    public bool Verify(string hash, string password) =>
        _inner.VerifyHashedPassword(Placeholder, hash, password) != PasswordVerificationResult.Failed;
}
