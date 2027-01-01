using System.Globalization;

namespace Itachi.Service;

/// <summary>Exact arithmetic for sums a model should not guess: money, time, percentages, roots. No code is run.</summary>
public static class Calculator
{
    public static string Show(double v) => Math.Abs(v) < 1e15 ? v.ToString("#,0.##########", CultureInfo.InvariantCulture) : v.ToString("0.######e+0", CultureInfo.InvariantCulture);

    /// <summary>Reads a sum such as “(1200 + 350) * 0.18 / 3” or “sqrt(144) + 2^10”.</summary>
    public static double Eval(string text)
    {
        var p = new Reader(text); var v = p.Sum(); p.Space();
        if (!p.Done) throw new FormatException($"I couldn't read “{text}” as a sum.");
        if (double.IsNaN(v) || double.IsInfinity(v) || Math.Abs(v) > 1e300) throw new FormatException("That sum has no finite answer.");
        return v;
    }

    sealed class Reader(string s)
    {
        int _at;
        public bool Done => _at >= s.Length;
        public void Space() { while (_at < s.Length && char.IsWhiteSpace(s[_at])) _at++; }
        bool Take(char ch) { Space(); if (_at < s.Length && s[_at] == ch) { _at++; return true; } return false; }
        public double Sum()
        {
            var v = Product();
            while (true) { if (Take('+')) v += Product(); else if (Take('-')) v -= Product(); else return v; }
        }
        double Product()
        {
            var v = Power();
            while (true)
            {
                Space();
                if (Take('*')) v *= Power();
                else if (Take('/')) { var d = Power(); if (d == 0) throw new FormatException("I can't divide by zero."); v /= d; }
                else if (Take('%')) { var d = Power(); if (d == 0) throw new FormatException("I can't divide by zero."); v %= d; }
                else return v;
            }
        }
        double Power()
        {
            var v = Unary();
            if (Take('^')) return Math.Pow(v, Power());
            return v;
        }
        double Unary()
        {
            if (Take('-')) return -Unary();
            if (Take('+')) return Unary();
            return Atom();
        }
        double Atom()
        {
            Space(); if (_at >= s.Length) throw new FormatException("The sum ends too early.");
            if (Take('(')) { var v = Sum(); if (!Take(')')) throw new FormatException("A bracket is not closed."); return v; }
            if (char.IsDigit(s[_at]) || s[_at] == '.')
            {
                var a = _at;
                while (_at < s.Length)
                {
                    // A comma joins a thousands group (1,200), but a comma between two sums separates arguments (min(12, 7)).
                    if (char.IsDigit(s[_at]) || s[_at] == '.') { _at++; continue; }
                    if (s[_at] == ',' && _at + 3 < s.Length && char.IsDigit(s[_at + 1]) && char.IsDigit(s[_at + 2]) && char.IsDigit(s[_at + 3]) && (_at + 4 >= s.Length || !char.IsDigit(s[_at + 4]))) { _at++; continue; }
                    break;
                }
                var part = s[a.._at].Replace(",", ""); if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) throw new FormatException($"“{part}” is not a number."); return v;
            }
            if (char.IsLetter(s[_at]))
            {
                var a = _at; while (_at < s.Length && char.IsLetter(s[_at])) _at++; var name = s[a.._at].ToLowerInvariant();
                if (name is "pi" or "e") return name == "pi" ? Math.PI : Math.E;
                if (!Take('(')) throw new FormatException($"I don't know “{name}”.");
                var args = new List<double> { Sum() };
                while (Take(',')) args.Add(Sum());
                if (!Take(')')) throw new FormatException("A bracket is not closed.");
                return name switch
                {
                    "sqrt" => Math.Sqrt(args[0]), "abs" => Math.Abs(args[0]), "round" => args.Count > 1 ? Math.Round(args[0], (int)args[1]) : Math.Round(args[0]),
                    "floor" => Math.Floor(args[0]), "ceil" => Math.Ceiling(args[0]), "min" => args.Min(), "max" => args.Max(),
                    "pow" => Math.Pow(args[0], args[1]), "log" or "ln" => Math.Log(args[0]), "log10" => Math.Log10(args[0]), "sin" => Math.Sin(args[0]), "cos" => Math.Cos(args[0]), "tan" => Math.Tan(args[0]),
                    _ => throw new FormatException($"I don't know “{name}”."),
                };
            }
            throw new FormatException($"I can't read “{s[_at..]}”.");
        }
    }
}
