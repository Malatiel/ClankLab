using System.Globalization;

namespace ClankLab
{
    internal static class UiText
    {
        internal static volatile bool Russian;
        internal static string Pick(string english, string russian)
        {
            return Russian ? russian : english;
        }

        internal static CultureInfo Culture
        {
            get { return CultureInfo.GetCultureInfo(Russian ? "ru-RU" : "en-US"); }
        }
    }
}
