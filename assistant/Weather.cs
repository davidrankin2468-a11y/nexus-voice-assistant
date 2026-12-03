using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class Weather
{
    private static readonly string[] Digits =
        { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" };
    private static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
    private readonly JavaScriptSerializer json = new JavaScriptSerializer();
    private readonly string settings;

    internal Weather(string folder)
    {
        settings = Path.Combine(folder, "weather-zip.txt");
    }

    internal static string ReadZip(string speech)
    {
        var result = "";
        foreach (var word in Regex.Split(speech.Trim(), @"[\s-]+"))
        {
            if (Regex.IsMatch(word, "^[0-9]+$")) result += word;
            else
            {
                int number = Array.IndexOf(Digits, word);
                if (number < 0 && word != "oh") return null;
                result += word == "oh" ? "0" : number.ToString(CultureInfo.InvariantCulture);
            }
        }
        return result.Length == 5 ? result : null;
    }

    internal async Task<string> GetTemperatureAsync(string zip)
    {
        try
        {
            var postalCode = zip ?? (File.Exists(settings) ? File.ReadAllText(settings).Trim() : null);
            if (postalCode == null || !Regex.IsMatch(postalCode, "^[0-9]{5}$")) return null;
            var places = json.Deserialize<Places>(await Client.GetStringAsync(
                "https://geocoding-api.open-meteo.com/v1/search?count=1&countryCode=US&name=" + postalCode));
            var place = places.results?.FirstOrDefault();
            if (place == null) return "I couldn't find that ZIP code. Ask for the temperature and try again with another ZIP code.";
            var url = string.Format(CultureInfo.InvariantCulture,
                "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=temperature_2m&temperature_unit=fahrenheit",
                place.latitude, place.longitude);
            var forecast = json.Deserialize<Forecast>(await Client.GetStringAsync(url));
            if (forecast.current?.temperature_2m == null) return "The current temperature is unavailable.";
            if (zip != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(settings));
                File.WriteAllText(settings, zip);
            }
            return $"It's about {Math.Round(forecast.current.temperature_2m.Value)} degrees Fahrenheit in {place.name}.";
        }
        catch (Exception error)
        {
            Trace.WriteLine(error);
            return "I couldn't get the outdoor temperature right now.";
        }
    }

    public sealed class Places
    {
        public Place[] results { get; set; }
    }

    public sealed class Place
    {
        public string name { get; set; }
        public double latitude { get; set; }
        public double longitude { get; set; }
    }

    public sealed class Forecast
    {
        public Conditions current { get; set; }
    }

    public sealed class Conditions
    {
        public double? temperature_2m { get; set; }
    }
}
