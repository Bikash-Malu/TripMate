using System.Text;
using FluentAssertions;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Services;
using TripMateAI.Application.Validators;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Application.Tests;

public class DocumentRulesTests
{
    [Theory]
    [InlineData(".pdf", "application/pdf")]
    [InlineData(".PDF", "application/pdf")]
    [InlineData(".jpeg", "image/jpeg")]
    [InlineData(".txt", "text/plain")]
    public void Allowed_extensions_map_to_our_own_content_type(string ext, string type) => DocumentFileRules.ContentTypeFor(ext).Should().Be(type);

    [Theory]
    [InlineData(".exe")] [InlineData(".html")] [InlineData(".svg")] [InlineData(".js")] [InlineData(".zip")] [InlineData("")]
    public void Anything_else_is_not_allowed(string ext) => DocumentFileRules.ContentTypeFor(ext).Should().BeNull();

    [Fact]
    public void Signatures_must_match_the_extension()
    {
        DocumentFileRules.LooksLike(".pdf", Encoding.ASCII.GetBytes("%PDF-1.7")).Should().BeTrue();
        DocumentFileRules.LooksLike(".pdf", Encoding.ASCII.GetBytes("MZ")).Should().BeFalse();
        DocumentFileRules.LooksLike(".png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0]).Should().BeTrue();
        DocumentFileRules.LooksLike(".jpg", [0xFF, 0xD8, 0xFF, 0xE0]).Should().BeTrue();
        DocumentFileRules.LooksLike(".webp", Encoding.ASCII.GetBytes("RIFF\0\0\0\0WEBPVP8 ")).Should().BeTrue();
        DocumentFileRules.LooksLike(".webp", Encoding.ASCII.GetBytes("RIFF\0\0\0\0WAVEfmt ")).Should().BeFalse();
        DocumentFileRules.LooksLike(".docx", [0x50, 0x4B, 0x03, 0x04]).Should().BeTrue();
        DocumentFileRules.LooksLike(".pdf", []).Should().BeFalse();
        DocumentFileRules.LooksLike(".exe", [0x4D, 0x5A]).Should().BeFalse();
    }

    [Fact]
    public void Text_must_be_utf8_without_nul_bytes()
    {
        DocumentFileRules.LooksLike(".txt", Encoding.UTF8.GetBytes("Café — ✓")).Should().BeTrue();
        DocumentFileRules.LooksLike(".txt", [0x41, 0x00]).Should().BeFalse();
        DocumentFileRules.LooksLike(".txt", [0xC3, 0x28]).Should().BeFalse();
    }

    [Theory]
    [InlineData("a.pdf", "a.pdf")]
    [InlineData("../../x/ticket.pdf", "ticket.pdf")]
    [InlineData(@"C:\Users\me\ticket.pdf", "ticket.pdf")]
    [InlineData("  spaced.pdf  ", "spaced.pdf")]
    [InlineData("bell\u0007.pdf", "bell.pdf")]
    [InlineData("...", "")]
    [InlineData(null, "")]
    public void File_names_lose_paths_and_control_characters(string? raw, string expected) => TripDocument.CleanFileName(raw).Should().Be(expected);

    [Fact]
    public void A_long_name_is_shortened_but_keeps_its_extension()
    {
        var cleaned = TripDocument.CleanFileName(new string('a', 400) + ".pdf");
        cleaned.Length.Should().Be(TripDocument.MaxFileNameLength);
        cleaned.Should().EndWith(".pdf");
    }

    [Fact]
    public void A_document_refuses_empty_oversized_and_nameless_files()
    {
        var t = Guid.NewGuid(); var u = Guid.NewGuid();
        TripDocument.Create(t, u, "a.pdf", "application/pdf", 10, DocumentCategory.Ticket, "k").FileName.Should().Be("a.pdf");
        FluentActions.Invoking(() => TripDocument.Create(t, u, "a.pdf", "application/pdf", 0, DocumentCategory.Ticket, "k")).Should().Throw<DomainException>();
        FluentActions.Invoking(() => TripDocument.Create(t, u, "a.pdf", "application/pdf", TripDocument.MaxBytes + 1, DocumentCategory.Ticket, "k")).Should().Throw<DomainException>();
        FluentActions.Invoking(() => TripDocument.Create(t, u, "..", "application/pdf", 10, DocumentCategory.Ticket, "k")).Should().Throw<DomainException>();
        FluentActions.Invoking(() => TripDocument.Create(t, u, "a.pdf", "application/pdf", 10, (DocumentCategory)99, "k")).Should().Throw<DomainException>();
    }

    private readonly AssistantRequestValidator _v = new();

    [Fact]
    public void Assistant_requests_are_bounded()
    {
        _v.Validate(new AssistantRequest("Hello", null)).IsValid.Should().BeTrue();
        _v.Validate(new AssistantRequest("", null)).IsValid.Should().BeFalse();
        _v.Validate(new AssistantRequest(new string('x', 1001), null)).IsValid.Should().BeFalse();
        _v.Validate(new AssistantRequest("x", Enumerable.Range(0, 10).Select(_ => new AssistantTurnDto("user", "t")).ToList())).IsValid.Should().BeTrue();
        _v.Validate(new AssistantRequest("x", Enumerable.Range(0, 11).Select(_ => new AssistantTurnDto("user", "t")).ToList())).IsValid.Should().BeFalse();
        _v.Validate(new AssistantRequest("x", [new("system", "t")])).IsValid.Should().BeFalse();
        _v.Validate(new AssistantRequest("x", [new("assistant", "")])).IsValid.Should().BeFalse();
    }
}
