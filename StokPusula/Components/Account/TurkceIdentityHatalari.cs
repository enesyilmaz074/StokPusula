using Microsoft.AspNetCore.Identity;

namespace StokPusula.Components.Account;

public class TurkceIdentityHatalari : IdentityErrorDescriber
{
    private static IdentityError H(string kod, string metin) => new() { Code = kod, Description = metin };
    public override IdentityError DefaultError() => H(nameof(DefaultError), "Bir hata oluştu, tekrar deneyin.");
    public override IdentityError DuplicateUserName(string u) => H(nameof(DuplicateUserName), "Bu e-posta ile bir hesap zaten var.");
    public override IdentityError DuplicateEmail(string e) => H(nameof(DuplicateEmail), "Bu e-posta ile bir hesap zaten var.");
    public override IdentityError InvalidEmail(string? e) => H(nameof(InvalidEmail), "Geçerli bir e-posta yazın.");
    public override IdentityError InvalidUserName(string? u) => H(nameof(InvalidUserName), "E-posta adresinde Türkçe harf veya özel karakter olamaz.");
    public override IdentityError PasswordMismatch() => H(nameof(PasswordMismatch), "Şimdiki şifre hatalı.");
    public override IdentityError PasswordTooShort(int n) => H(nameof(PasswordTooShort), $"Şifre en az {n} karakter olmalı.");
    public override IdentityError PasswordRequiresDigit() => H(nameof(PasswordRequiresDigit), "Şifrede en az bir rakam olmalı.");
    public override IdentityError PasswordRequiresLower() => H(nameof(PasswordRequiresLower), "Şifrede en az bir küçük harf olmalı.");
    public override IdentityError PasswordRequiresUpper() => H(nameof(PasswordRequiresUpper), "Şifrede en az bir büyük harf olmalı.");
}
