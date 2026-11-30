using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace LobbySync
{
    /// <summary>场景服用它确认“这个连接是哪个玩家”。</summary>
    public interface ITicketVerifier
    {
        bool TryVerify(string ticket, out int playerId);
    }

    /// <summary>
    /// 带签名的入场票：业务服签发，场景服验证，两边只需共享一个密钥，不需要互相通信，
    /// 所以业务服和场景服可以部署在不同机器上。
    /// </summary>
    public sealed class HmacTicketAuthority : ITicketVerifier
    {
        readonly byte[] secret;
        readonly Func<long> unixSeconds;

        public HmacTicketAuthority(byte[] secret, Func<long> unixSeconds = null)
        {
            if (secret == null || secret.Length < 16) throw new ArgumentException("密钥至少 16 字节");
            this.secret = secret;
            this.unixSeconds = unixSeconds ?? (() => DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        }

        public string Issue(int playerId, int ttlSeconds)
        {
            string body = playerId.ToString(CultureInfo.InvariantCulture) + "." + (unixSeconds() + ttlSeconds).ToString(CultureInfo.InvariantCulture);
            return body + "." + Sign(body);
        }

        public bool TryVerify(string ticket, out int playerId)
        {
            playerId = 0;
            if (string.IsNullOrEmpty(ticket) || ticket.Length > 256) return false;
            string[] parts = ticket.Split('.');
            if (parts.Length != 3) return false;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)) return false;
            if (!long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long expiry)) return false;
            if (!FixedTimeEquals(Sign(parts[0] + "." + parts[1]), parts[2])) return false;
            if (expiry < unixSeconds()) return false;
            playerId = id;
            return true;
        }

        string Sign(string body)
        {
            using (var hmac = new HMACSHA256(secret))
            {
                byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(body));
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        static bool FixedTimeEquals(string a, string b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
