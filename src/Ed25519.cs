using System;
using System.Security.Cryptography;

namespace KeroseneSetup
{
    // Ed25519 (RFC 8032), ported from TweetNaCl (public domain): the signature the Workshop's catalog carries.
    // .NET Framework 4.8 has none. Verify is what the installer uses; Sign makes signed catalogs for the tests.
    static class Ed25519
    {
        static long[] Gf(params long[] init)
        {
            var r = new long[16];
            for (int i = 0; i < init.Length; i++)
                r[i] = init[i];
            return r;
        }

        static readonly long[] Gf0 = Gf(), Gf1 = Gf(1),
            D = Gf(0x78a3, 0x1359, 0x4dca, 0x75eb, 0xd8ab, 0x4141, 0x0a4d, 0x0070, 0xe898, 0x7779, 0x4079, 0x8cc7, 0xfe73,
                   0x2b6f, 0x6cee, 0x5203),
            D2 = Gf(0xf159, 0x26b2, 0x9b94, 0xebd6, 0xb156, 0x8283, 0x149a, 0x00e0, 0xd130, 0xeef3, 0x80f2, 0x198e, 0xfce7,
                    0x56df, 0xd9dc, 0x2406),
            X = Gf(0xd51a, 0x8f25, 0x2d60, 0xc956, 0xa7b2, 0x9525, 0xc760, 0x692c, 0xdc5c, 0xfdd6, 0xe231, 0xc0a4, 0x53fe,
                   0xcd6e, 0x36d3, 0x2169),
            Y = Gf(0x6658, 0x6666, 0x6666, 0x6666, 0x6666, 0x6666, 0x6666, 0x6666, 0x6666, 0x6666, 0x6666, 0x6666, 0x6666,
                   0x6666, 0x6666, 0x6666),
            I = Gf(0xa0b0, 0x4a0e, 0x1b27, 0xc4ee, 0xe478, 0xad2f, 0x1806, 0x2f43, 0xd7a7, 0x3dfb, 0x0099, 0x2b4d, 0xdf0b,
                   0x4fc1, 0x2480, 0x2b83);

        static readonly long[] L = { 0xed, 0xd3, 0xf5, 0x5c, 0x1a, 0x63, 0x12, 0x58, 0xd6, 0x9c, 0xf7, 0xa2, 0xde, 0xf9,
                                     0xde, 0x14, 0,    0,    0,    0,    0,    0,    0,    0,    0,    0,    0,    0,
                                     0,    0,    0,    0x10 };

        static bool Equal32(byte[] x, int xi, byte[] y, int yi)
        {
            int d = 0;
            for (int i = 0; i < 32; i++)
                d |= x[xi + i] ^ y[yi + i];
            return d == 0;
        }

        static void Set(long[] r, long[] a)
        {
            Array.Copy(a, r, 16);
        }

        static void Carry(long[] o)
        {
            for (int i = 0; i < 16; i++)
            {
                o[i] += 1L << 16;
                long c = o[i] >> 16;
                o[(i + 1) * (i < 15 ? 1 : 0)] += c - 1 + 37 * (c - 1) * (i == 15 ? 1 : 0);
                o[i] -= c << 16;
            }
        }

        static void Select(long[] p, long[] q, int b)
        {
            long c = ~(b - 1);
            for (int i = 0; i < 16; i++)
            {
                long t = c & (p[i] ^ q[i]);
                p[i] ^= t;
                q[i] ^= t;
            }
        }

        static void Pack25519(byte[] o, int oi, long[] n)
        {
            var m = new long[16];
            var t = new long[16];
            Set(t, n);
            Carry(t);
            Carry(t);
            Carry(t);
            for (int j = 0; j < 2; j++)
            {
                m[0] = t[0] - 0xffed;
                for (int i = 1; i < 15; i++)
                {
                    m[i] = t[i] - 0xffff - ((m[i - 1] >> 16) & 1);
                    m[i - 1] &= 0xffff;
                }
                m[15] = t[15] - 0x7fff - ((m[14] >> 16) & 1);
                int b = (int)((m[15] >> 16) & 1);
                m[14] &= 0xffff;
                Select(t, m, 1 - b);
            }
            for (int i = 0; i < 16; i++)
            {
                o[oi + 2 * i] = (byte)(t[i] & 0xff);
                o[oi + 2 * i + 1] = (byte)(t[i] >> 8);
            }
        }

        static bool NotEqual25519(long[] a, long[] b)
        {
            var c = new byte[32];
            var d = new byte[32];
            Pack25519(c, 0, a);
            Pack25519(d, 0, b);
            return !Equal32(c, 0, d, 0);
        }

        static int Parity(long[] a)
        {
            var d = new byte[32];
            Pack25519(d, 0, a);
            return d[0] & 1;
        }

        static void Unpack25519(long[] o, byte[] n, int ni)
        {
            for (int i = 0; i < 16; i++)
                o[i] = n[ni + 2 * i] + ((long)n[ni + 2 * i + 1] << 8);
            o[15] &= 0x7fff;
        }

        static void Add(long[] o, long[] a, long[] b)
        {
            for (int i = 0; i < 16; i++)
                o[i] = a[i] + b[i];
        }

        static void Sub(long[] o, long[] a, long[] b)
        {
            for (int i = 0; i < 16; i++)
                o[i] = a[i] - b[i];
        }

        static void Mul(long[] o, long[] a, long[] b)
        {
            var t = new long[31];
            for (int i = 0; i < 16; i++)
                for (int j = 0; j < 16; j++)
                    t[i + j] += a[i] * b[j];
            for (int i = 0; i < 15; i++)
                t[i] += 38 * t[i + 16];
            Array.Copy(t, o, 16);
            Carry(o);
            Carry(o);
        }

        static void Square(long[] o, long[] a)
        {
            Mul(o, a, a);
        }

        static void Inverse(long[] o, long[] i)
        {
            var c = new long[16];
            Set(c, i);
            for (int a = 253; a >= 0; a--)
            {
                Square(c, c);
                if (a != 2 && a != 4)
                    Mul(c, c, i);
            }
            Set(o, c);
        }

        static void Pow2523(long[] o, long[] i)
        {
            var c = new long[16];
            Set(c, i);
            for (int a = 250; a >= 0; a--)
            {
                Square(c, c);
                if (a != 1)
                    Mul(c, c, i);
            }
            Set(o, c);
        }

        static long[][] Point()
        {
            return new[] { new long[16], new long[16], new long[16], new long[16] };
        }

        static void AddPoint(long[][] p, long[][] q)
        {
            long[] a = new long[16], b = new long[16], c = new long[16], d = new long[16], t = new long[16],
                   e = new long[16], f = new long[16], g = new long[16], h = new long[16];
            Sub(a, p[1], p[0]);
            Sub(t, q[1], q[0]);
            Mul(a, a, t);
            Add(b, p[0], p[1]);
            Add(t, q[0], q[1]);
            Mul(b, b, t);
            Mul(c, p[3], q[3]);
            Mul(c, c, D2);
            Mul(d, p[2], q[2]);
            Add(d, d, d);
            Sub(e, b, a);
            Sub(f, d, c);
            Add(g, d, c);
            Add(h, b, a);
            Mul(p[0], e, f);
            Mul(p[1], h, g);
            Mul(p[2], g, f);
            Mul(p[3], e, h);
        }

        static void Swap(long[][] p, long[][] q, int b)
        {
            for (int i = 0; i < 4; i++)
                Select(p[i], q[i], b);
        }

        static void Pack(byte[] r, int ri, long[][] p)
        {
            long[] tx = new long[16], ty = new long[16], zi = new long[16];
            Inverse(zi, p[2]);
            Mul(tx, p[0], zi);
            Mul(ty, p[1], zi);
            Pack25519(r, ri, ty);
            r[ri + 31] ^= (byte)(Parity(tx) << 7);
        }

        static void ScalarMult(long[][] p, long[][] q, byte[] s, int si)
        {
            Set(p[0], Gf0);
            Set(p[1], Gf1);
            Set(p[2], Gf1);
            Set(p[3], Gf0);
            for (int i = 255; i >= 0; --i)
            {
                int b = (s[si + i / 8] >> (i & 7)) & 1;
                Swap(p, q, b);
                AddPoint(q, p);
                AddPoint(p, p);
                Swap(p, q, b);
            }
        }

        static void ScalarBase(long[][] p, byte[] s, int si)
        {
            var q = Point();
            Set(q[0], X);
            Set(q[1], Y);
            Set(q[2], Gf1);
            Mul(q[3], X, Y);
            ScalarMult(p, q, s, si);
        }

        static void ModL(byte[] r, int ri, long[] x)
        {
            long carry;
            for (int i = 63; i >= 32; --i)
            {
                carry = 0;
                int j;
                for (j = i - 32; j < i - 12; ++j)
                {
                    x[j] += carry - 16 * x[i] * L[j - (i - 32)];
                    carry = (x[j] + 128) >> 8;
                    x[j] -= carry << 8;
                }
                x[j] += carry;
                x[i] = 0;
            }
            carry = 0;
            for (int j = 0; j < 32; j++)
            {
                x[j] += carry - (x[31] >> 4) * L[j];
                carry = x[j] >> 8;
                x[j] &= 255;
            }
            for (int j = 0; j < 32; j++)
                x[j] -= carry * L[j];
            for (int i = 0; i < 32; i++)
            {
                x[i + 1] += x[i] >> 8;
                r[ri + i] = (byte)(x[i] & 255);
            }
        }

        static void Reduce(byte[] r)
        {
            var x = new long[64];
            for (int i = 0; i < 64; i++)
                x[i] = r[i];
            for (int i = 0; i < 64; i++)
                r[i] = 0;
            ModL(r, 0, x);
        }

        static byte[] Sha512(params byte[][] parts)
        {
            using (var sha = SHA512.Create())
            {
                foreach (var p in parts)
                    sha.TransformBlock(p, 0, p.Length, null, 0);
                sha.TransformFinalBlock(new byte[0], 0, 0);
                return sha.Hash;
            }
        }

        static bool UnpackNegative(long[][] r, byte[] p)
        {
            long[] t = new long[16], chk = new long[16], num = new long[16], den = new long[16], den2 = new long[16],
                   den4 = new long[16], den6 = new long[16];
            Set(r[2], Gf1);
            Unpack25519(r[1], p, 0);
            Square(num, r[1]);
            Mul(den, num, D);
            Sub(num, num, r[2]);
            Add(den, r[2], den);
            Square(den2, den);
            Square(den4, den2);
            Mul(den6, den4, den2);
            Mul(t, den6, num);
            Mul(t, t, den);
            Pow2523(t, t);
            Mul(t, t, num);
            Mul(t, t, den);
            Mul(t, t, den);
            Mul(r[0], t, den);
            Square(chk, r[0]);
            Mul(chk, chk, den);
            if (NotEqual25519(chk, num))
                Mul(r[0], r[0], I);
            Square(chk, r[0]);
            Mul(chk, chk, den);
            if (NotEqual25519(chk, num))
                return false;
            if (Parity(r[0]) == (p[31] >> 7))
                Sub(r[0], Gf0, r[0]);
            Mul(r[3], r[0], r[1]);
            return true;
        }

        // S must be below the group order L: a canonical signature only (RFC 8032, 5.1.7).
        static bool Canonical(byte[] sig)
        {
            for (int i = 31; i >= 0; i--)
            {
                if (sig[32 + i] < L[i])
                    return true;
                if (sig[32 + i] > L[i])
                    return false;
            }
            return false;
        }

        public static bool Verify(byte[] signature, byte[] message, byte[] publicKey)
        {
            if (signature == null || signature.Length != 64 || publicKey == null || publicKey.Length != 32 ||
                message == null || !Canonical(signature))
                return false;
            var q = Point();
            if (!UnpackNegative(q, publicKey))
                return false;
            var r = new byte[32];
            Array.Copy(signature, r, 32);
            var h = Sha512(r, publicKey, message);
            Reduce(h);
            var p = Point();
            ScalarMult(p, q, h, 0);
            ScalarBase(q, signature, 32);
            AddPoint(p, q);
            var t = new byte[32];
            Pack(t, 0, p);
            return Equal32(signature, 0, t, 0);
        }

        static byte[] Expand(byte[] seed)
        {
            var d = Sha512(seed);
            d[0] &= 248;
            d[31] &= 127;
            d[31] |= 64;
            return d;
        }

        public static byte[] PublicKey(byte[] seed)
        {
            var p = Point();
            ScalarBase(p, Expand(seed), 0);
            var pk = new byte[32];
            Pack(pk, 0, p);
            return pk;
        }

        public static byte[] Sign(byte[] message, byte[] seed)
        {
            var d = Expand(seed);
            var pk = PublicKey(seed);
            var prefix = new byte[32];
            Array.Copy(d, 32, prefix, 0, 32);
            var r = Sha512(prefix, message);
            Reduce(r);
            var p = Point();
            ScalarBase(p, r, 0);
            var sig = new byte[64];
            Pack(sig, 0, p);
            var R = new byte[32];
            Array.Copy(sig, R, 32);
            var h = Sha512(R, pk, message);
            Reduce(h);
            var x = new long[64];
            for (int i = 0; i < 32; i++)
                x[i] = r[i];
            for (int i = 0; i < 32; i++)
                for (int j = 0; j < 32; j++)
                    x[i + j] += h[i] * (long)d[j];
            ModL(sig, 32, x);
            return sig;
        }

        public static byte[] Hex(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length % 2 != 0)
                return null;
            var b = new byte[s.Length / 2];
            for (int i = 0; i < b.Length; i++)
            {
                int hi = Nibble(s[2 * i]), lo = Nibble(s[2 * i + 1]);
                if (hi < 0 || lo < 0)
                    return null;
                b[i] = (byte)(hi * 16 + lo);
            }
            return b;
        }

        static int Nibble(char c)
        {
            return c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1;
        }
    }
}
