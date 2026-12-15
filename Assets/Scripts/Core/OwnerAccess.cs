using System;
using System.Text;
using UnityEngine;

namespace ElectricRide.Core
{
    /// <summary>
    /// The game owner's access (the administrator's menu and scooter).
    ///
    /// The owner code is never stored in the project: the repository only holds a random
    /// salt and a check value. Typing the code derives a key with 200 000 chained SHA-256
    /// rounds (slow on purpose, so guessing codes from the public check is impractical);
    /// the key, not the code, is kept on the phone, and the check is SHA-256(key + tag).
    /// Without the code nobody can produce a key that passes the check.
    ///
    /// The game is played offline for now: once the online phase exists, admin rights will
    /// have to be granted by the server too, never by the app alone.
    /// </summary>
    public static class OwnerAccess
    {
        const string PrefKey = "er_owner_key";
        const string CheckTag = "ER-OWNER-CHECK";
        const string DeriveTag = "ER-OWNER";

        // public values (useless without the code)
        const string VaultSalt = "0dd97ed778cfaf71ffae6325e960092b";
        const string VaultCheck = "23adff0a6a57411a4186aa2015f573d45183831f173b8de43ddb3c3a2d693368";
        const int VaultIterations = 200000;

        public const int MaxAttempts = 5;
        public const float LockoutSeconds = 60f;

        static string salt = VaultSalt, check = VaultCheck;
        static int iterations = VaultIterations;
        static bool? cached;
        static int failures;
        static float lockedUntil = -1f;

        /// <summary>Raised when this device gains or loses the owner access.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            cached = null;
            failures = 0;
            lockedUntil = -1f;
            Changed = null;
            salt = VaultSalt;
            check = VaultCheck;
            iterations = VaultIterations;
        }

        /// <summary>True when this device has been unlocked with the owner code.</summary>
        public static bool IsOwner
        {
            get
            {
                if (!cached.HasValue) cached = KeyPasses(Sha256.FromHex(PlayerPrefs.GetString(PrefKey, "")));
                return cached.Value;
            }
        }

        /// <summary>Seconds before another code can be tried (after too many wrong codes).</summary>
        public static float LockoutLeft => Mathf.Max(0f, lockedUntil - Time.realtimeSinceStartup);

        /// <summary>Upper case letters and digits only: spaces, dashes and case do not matter.</summary>
        public static string Normalize(string code)
        {
            if (string.IsNullOrEmpty(code)) return "";
            var sb = new StringBuilder(code.Length);
            foreach (char ch in code.ToUpperInvariant())
                if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) sb.Append(ch);
            return sb.ToString();
        }

        /// <summary>The slow key derivation (also used by the tests with a test salt).</summary>
        public static byte[] DeriveKey(string code, byte[] saltBytes, int rounds)
        {
            byte[] codeBytes = Encoding.UTF8.GetBytes(Normalize(code));
            byte[] tag = Encoding.ASCII.GetBytes(DeriveTag);
            var first = new byte[saltBytes.Length + tag.Length + codeBytes.Length];
            Buffer.BlockCopy(saltBytes, 0, first, 0, saltBytes.Length);
            Buffer.BlockCopy(tag, 0, first, saltBytes.Length, tag.Length);
            Buffer.BlockCopy(codeBytes, 0, first, saltBytes.Length + tag.Length, codeBytes.Length);
            byte[] k = Sha256.Hash(first);
            var buf = new byte[32 + saltBytes.Length];
            Buffer.BlockCopy(saltBytes, 0, buf, 32, saltBytes.Length);
            for (int i = 1; i < rounds; i++)
            {
                Buffer.BlockCopy(k, 0, buf, 0, 32);
                k = Sha256.Hash(buf);
            }
            return k;
        }

        public static byte[] CheckOf(byte[] key)
        {
            byte[] tag = Encoding.ASCII.GetBytes(CheckTag);
            var b = new byte[key.Length + tag.Length];
            Buffer.BlockCopy(key, 0, b, 0, key.Length);
            Buffer.BlockCopy(tag, 0, b, key.Length, tag.Length);
            return Sha256.Hash(b);
        }

        static bool KeyPasses(byte[] key)
        {
            if (key == null || key.Length != 32) return false;
            return Sha256.ToHex(CheckOf(key)) == check;
        }

        public enum Result { Unlocked, WrongCode, LockedOut }

        /// <summary>Checks a typed code; on success the device keeps the access.</summary>
        public static Result TryUnlock(string code)
        {
            if (LockoutLeft > 0f) return Result.LockedOut;
            string n = Normalize(code);
            if (n.Length < 4) return Fail();
            byte[] key = DeriveKey(n, Sha256.FromHex(salt), iterations);
            if (!KeyPasses(key)) return Fail();
            failures = 0;
            PlayerPrefs.SetString(PrefKey, Sha256.ToHex(key));
            PlayerPrefs.Save();
            cached = true;
            Changed?.Invoke();
            return Result.Unlocked;
        }

        static Result Fail()
        {
            failures++;
            if (failures >= MaxAttempts)
            {
                failures = 0;
                lockedUntil = Time.realtimeSinceStartup + LockoutSeconds;
                return Result.LockedOut;
            }
            return Result.WrongCode;
        }

        /// <summary>Removes the access from this device (the code unlocks it again).</summary>
        public static void Lock()
        {
            PlayerPrefs.DeleteKey(PrefKey);
            PlayerPrefs.Save();
            cached = false;
            Changed?.Invoke();
        }

        /// <summary>
        /// Tests only: swaps the vault for one made from a known test code (the real code is
        /// not in the project, so the tests cannot use it). <see cref="UseRealVault"/> undoes it.
        /// </summary>
        public static void UseTestVault(string saltHex, string checkHex, int rounds)
        {
            salt = saltHex;
            check = checkHex;
            iterations = rounds;
            cached = null;
            failures = 0;
            lockedUntil = -1f;
        }

        public static void UseRealVault()
        {
            salt = VaultSalt;
            check = VaultCheck;
            iterations = VaultIterations;
            cached = null;
            failures = 0;
            lockedUntil = -1f;
        }

        /// <summary>The real vault's public values, for the test that checks it is well formed.</summary>
        public static string RealCheck => VaultCheck;
        public static string RealSalt => VaultSalt;
        public static int RealIterations => VaultIterations;
    }
}
