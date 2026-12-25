using System.Text;
using System.Text.RegularExpressions;

namespace RealEstateAPI.Services
{
    public interface IWhatsAppService
    {
        /// <summary>
        /// الرقم بالصيغة الدولية (أرقام فقط) أو null لو الرقم مش صالح
        /// </summary>
        string? NormalizeNumber(string? number);

        /// <summary>
        /// رقم التواصل مع المستخدم، أو null لو قافل واتساب أو مفيش رقم صالح
        /// </summary>
        string? GetContactNumber(User user);

        /// <summary>
        /// رابط المحادثة، أو null لو الرقم مش صالح
        /// </summary>
        string? GenerateLink(string? number, string message);
    }

    public class WhatsAppService : IWhatsAppService
    {
        // الرقم التجريبي اللي كان بيتسجل مع أول أدمن، ومش رقم حقيقي
        private const string SeedPlaceholder = "+1234567890";

        public string? NormalizeNumber(string? number)
        {
            var text = number?.Trim() ?? string.Empty;
            if (text.Length == 0 || text == SeedPlaceholder)
                return null;

            var digits = new StringBuilder();
            foreach (var c in text)
            {
                // بيشمل الأرقام العربية (٠١٢...)
                if (char.IsDigit(c))
                    digits.Append((int)char.GetNumericValue(c));
                else if (!" +-()".Contains(c))
                    return null;
            }

            var value = digits.ToString();
            var international = text.StartsWith('+');
            if (value.StartsWith("00"))
            {
                value = value[2..];
                international = true;
            }

            // الموبايل المصري: 010... أو 10... أو 2010... أو 20010...
            var egyptian = Regex.Match(value, @"^(?:20)?0?(1[0125][0-9]{8})$");
            if (egyptian.Success && (!international || value.StartsWith("20")))
                return "20" + egyptian.Groups[1].Value;

            return Regex.IsMatch(value, @"^[1-9][0-9]{9,14}$") ? value : null;
        }

        public string? GetContactNumber(User user)
        {
            if (!user.EnableWhatsApp)
                return null;

            return NormalizeNumber(user.WhatsAppNumber) ?? NormalizeNumber(user.PhoneNumber);
        }

        public string? GenerateLink(string? number, string message)
        {
            var normalized = NormalizeNumber(number);
            return normalized == null
                ? null
                : $"https://wa.me/{normalized}?text={Uri.EscapeDataString(message)}";
        }
    }
}
