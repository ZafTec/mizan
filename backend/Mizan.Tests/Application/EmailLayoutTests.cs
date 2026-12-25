using FluentAssertions;
using MimeKit;
using Mizan.Application.Auth;
using Mizan.Application.Interfaces;
using Mizan.Application.Mail;
using Mizan.Infrastructure.Email;
using Xunit;

namespace Mizan.Tests.Application;

/// <summary>#157: every email Mizan sends has the one layout, readable as HTML and as plain text.</summary>
public sealed class EmailLayoutTests
{
    private const string Url = "https://mizan.test/verify?token=a&next=b";

    public static TheoryData<string, OutgoingEmail> Emails => new()
    {
        { "verification", AuthEmails.Verification("a@b.c", "Selam", Url) },
        { "password reset", AuthEmails.PasswordReset("a@b.c", null, Url) },
        { "sign-in", AuthEmails.SignInNotification("a@b.c", "Selam", "203.0.113.4", null) },
        { "announcement", MailTemplates.Announcement("a@b.c", "Selam", "New recipes", "First.\n\nSecond line\nthird line.") },
        { "contact notice", MailTemplates.ContactReceived("a@b.c", "Sam", "sam@b.c", "Help", "It broke.", Url) },
        { "contact reply", MailTemplates.ContactReply("a@b.c", "Sam", "Help", "Fixed.") },
        { "test", MailTemplates.SettingsTest("a@b.c", "2026-12-25 04:00:00Z") },
        {
            "notification", MailTemplates.Notification("a@b.c", "Selam", "Dinner is planned", "Tonight's dinner is ready to cook.",
                [("Dinner", "Doro wat"), ("Energy", "640 kcal")], [("Open the plan", Url), ("Shopping list", "https://mizan.test/list")])
        },
        { "marketing", MailTemplates.Notification("a@b.c", "Selam", "New in Mizan", "See what changed.", [], [], "https://mizan.test/opt-out/x") },
    };

    [Theory]
    [MemberData(nameof(Emails))]
    public void EveryEmail_HasTheLayout_AndTheSameWordsInPlainText(string kind, OutgoingEmail email)
    {
        email.Html.Should().StartWith("<!doctype html>", kind);
        email.Html.Should().Contain("cid:mizan-logo").And.Contain(">Mizan</td>").And.Contain("max-width:560px").And.Contain("width=device-width");
        email.Html.Should().NotContain("<script").And.NotContain("https://mizan.test/logo", "a remote picture is blocked until the person allows it");
        email.Text.Should().StartWith("Hello").And.NotContain("<p").And.NotContain("&amp;");
        foreach (var line in email.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(l => !l.Contains(": ")))
            System.Net.WebUtility.HtmlDecode(email.Html).Should().Contain(line, kind);
    }

    [Fact]
    public void WhatAPersonWrote_IsText_NotMarkup()
    {
        var email = MailTemplates.ContactReceived("a@b.c", "<b>Sam</b>", "sam@b.c", "\"Hi\"", "<img src=x onerror=alert(1)>\nnext", Url);

        email.Html.Should().NotContain("<b>Sam").And.NotContain("<img src=x");
        email.Html.Should().Contain("&lt;img src=x onerror=alert(1)&gt;<br>next");
        email.Html.Should().Contain("href=\"https://mizan.test/verify?token=a&amp;next=b\"");
    }

    [Fact]
    public void ANotification_ShowsItsFactsAsRows_ItsFirstLinkAsTheButton_AndTheWayOut()
    {
        var email = MailTemplates.Notification("a@b.c", null, "News", null,
            [("Energy", "640 kcal")], [("Open", Url), ("More", "https://mizan.test/more")], "https://mizan.test/opt-out/x");

        email.Text.Should().Be(
            $"Hello,\n\nNews\n\nEnergy: 640 kcal\n\nOpen: {Url}\n\nMore: https://mizan.test/more\n\n"
            + "You get news and offers because you turned them on. Turn them off: https://mizan.test/opt-out/x\n");
        email.Html.Should().Contain("<a href=\"https://mizan.test/opt-out/x\"").And.Contain("If the button does not work");
    }

    [Fact]
    public void TheLogo_TravelsInTheMessage()
    {
        var body = SmtpEmailSender.BodyOf(MailTemplates.SettingsTest("a@b.c", "now"));

        var message = new MimeMessage { Body = body };
        message.TextBody.Should().StartWith("Hello,");
        message.HtmlBody.Should().Contain("cid:mizan-logo");
        message.Attachments.Should().BeEmpty("the logo is part of the page, not a file to download");
        message.BodyParts.OfType<MimePart>().Should().ContainSingle(p => p.ContentId == EmailLayout.LogoContentId)
            .Which.ContentType.MimeType.Should().Be("image/png");
    }
}
