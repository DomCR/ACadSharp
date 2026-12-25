using System.Globalization;
using System.Text.RegularExpressions;

namespace ACadSharp.IO;

internal static class CadTextEncoding
{
	private static readonly Regex _unicodeEscape = new Regex(@"\\U\+([0-9a-f]{4})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	internal static string DecodeUnicodeEscapes(string value) => _unicodeEscape.Replace(value,
		match => ((char)int.Parse(match.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString());
}
