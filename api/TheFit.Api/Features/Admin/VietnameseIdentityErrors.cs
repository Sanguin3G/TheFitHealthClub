using Microsoft.AspNetCore.Identity;

namespace TheFit.Api.Features.Admin;

/// <summary>Password and account messages in plain Vietnamese, saying what to do rather than what rule failed.</summary>
public sealed class VietnameseIdentityErrors : IdentityErrorDescriber
{
    private static IdentityError E(string code, string text) => new() { Code = code, Description = text };

    public override IdentityError PasswordMismatch() => E(nameof(PasswordMismatch), "Mật khẩu hiện tại chưa đúng. Nhập lại mật khẩu bạn đang dùng để đăng nhập.");
    public override IdentityError PasswordTooShort(int length) => E(nameof(PasswordTooShort), $"Mật khẩu mới cần ít nhất {length} ký tự. Một câu ngắn dễ nhớ là lựa chọn tốt.");
    public override IdentityError PasswordRequiresDigit() => E(nameof(PasswordRequiresDigit), "Mật khẩu mới cần có ít nhất một chữ số (0–9).");
    public override IdentityError PasswordRequiresLower() => E(nameof(PasswordRequiresLower), "Mật khẩu mới cần có ít nhất một chữ thường (a–z).");
    public override IdentityError PasswordRequiresUpper() => E(nameof(PasswordRequiresUpper), "Mật khẩu mới cần có ít nhất một chữ hoa (A–Z).");
    public override IdentityError PasswordRequiresNonAlphanumeric() => E(nameof(PasswordRequiresNonAlphanumeric), "Mật khẩu mới cần có ít nhất một ký tự đặc biệt (vd. ! @ #).");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => E(nameof(PasswordRequiresUniqueChars), $"Mật khẩu mới cần ít nhất {uniqueChars} ký tự khác nhau.");
    public override IdentityError InvalidToken() => E(nameof(InvalidToken), "Mã xác nhận chưa đúng hoặc đã hết hạn. Thử lại với mã mới.");
    public override IdentityError DuplicateEmail(string email) => E(nameof(DuplicateEmail), $"Email {email} đã được dùng cho tài khoản khác.");
    public override IdentityError InvalidEmail(string? email) => E(nameof(InvalidEmail), $"Email \"{email}\" chưa đúng dạng (vd. ten@gmail.com).");
    public override IdentityError DefaultError() => E(nameof(DefaultError), "Chưa lưu được thay đổi tài khoản. Thử lại; nếu vẫn lỗi, bấm Báo lỗi.");
}
