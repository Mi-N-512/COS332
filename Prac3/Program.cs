using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Collections.Generic;

class Program
{
    //Open on port 8080 not 80 due to linux locking it
    const int PORT = 8080;

    //Declare dictionary of regions and cities
    static Dictionary<string, Dictionary<string, (string City, string Zone)>> regionalData =
    new Dictionary<string, Dictionary<string, (string, string)>>
    {
        { "North America", new Dictionary<string, (string,string)> {
            { "USA", ("New York", "America/New_York") },
            { "Canada", ("Toronto", "America/Toronto") },
            { "Mexico", ("Mexico City", "America/Mexico_City") }
        }},

        { "Central America", new Dictionary<string, (string,string)> {
            { "Costa Rica", ("San Jose", "America/Costa_Rica") },
            { "Panama", ("Panama City", "America/Panama") },
            { "Guatemala", ("Guatemala City", "America/Guatemala") }
        }},

        { "South America", new Dictionary<string, (string,string)> {
            { "Brazil", ("Sao Paulo", "America/Sao_Paulo") },
            { "Argentina", ("Buenos Aires", "America/Argentina/Buenos_Aires") },
            { "Colombia", ("Bogota", "America/Bogota") }
        }},

        { "Western Europe", new Dictionary<string, (string,string)> {
            { "United Kingdom", ("London", "Europe/London") },
            { "France", ("Paris", "Europe/Paris") },
            { "Germany", ("Berlin", "Europe/Berlin") }
        }},

        { "Balkans", new Dictionary<string, (string,string)> {
            { "Serbia", ("Belgrade", "Europe/Belgrade") },
            { "Bulgaria", ("Sofia", "Europe/Sofia") },
            { "Greece", ("Athens", "Europe/Athens") }
        }},

        { "Central Asia", new Dictionary<string, (string,string)> {
            { "Uzbekistan", ("Tashkent", "Asia/Tashkent") },
            { "Kazakhstan", ("Almaty", "Asia/Almaty") },
            { "Kyrgyzstan", ("Bishkek", "Asia/Bishkek") }
        }},

        { "Oceania", new Dictionary<string, (string,string)> {
            { "Australia", ("Sydney", "Australia/Sydney") },
            { "New Zealand", ("Auckland", "Pacific/Auckland") },
            { "Fiji", ("Suva", "Pacific/Fiji") }
        }}
    };

    //Declare dictionary of region colours
    static Dictionary<string,string> regionColors = new Dictionary<string,string>
    {
        { "Southern Africa", "#d1ecf1" },
        { "North America", "#f8d7da" },
        { "Central America", "#d4edda" },
        { "South America", "#fff3cd" },
        { "Western Europe", "#e2e3e5" },
        { "Balkans", "#fdfdfe" },
        { "Central Asia", "#e0e0ff" },
        { "Oceania", "#ffe0f0" }
    };

    //Main class for server
    static void Main()
    {
        //Open port 8080
        TcpListener server = new TcpListener(IPAddress.Any, PORT);
        server.Start();

        Console.WriteLine("Server running at http://127.0.0.1:" + PORT);
        Console.WriteLine("Press ctrl+c to exit.");

        //Continuous loop to handle incoming browser connections
        while (true)
        {
            //Accept connection and get the data stream
            using TcpClient client = server.AcceptTcpClient();
            using NetworkStream stream = client.GetStream();

            //Read incoming raw request bytes into the buffer
            byte[] buffer = new byte[4096];
            int bytesRead = stream.Read(buffer, 0, buffer.Length);

            //Skip if request is empty
            if (bytesRead == 0) continue;

            //Convert request to string and extract the URL path
            string request = Encoding.ASCII.GetString(buffer, 0, bytesRead);
            string path = request.Split(' ')[1];

            string selectedCity = null;

            //Check for city selection via query string
            if (path.Contains("?city="))
                selectedCity = path.Split("city=")[1];

            string body;
            string status;

            //Route to regions dashboard
            if (path.StartsWith("/regions"))
            {
                status = "HTTP/1.1 200 OK\r\n";
                body = GenerateRegionsPage();
            }
            //Route to main home page
            else if (path.StartsWith("/") || path.StartsWith("/?"))
            {
                status = "HTTP/1.1 200 OK\r\n";
                body = GenerateMainPage(selectedCity);
            }
            //Handle 404 for unknown paths
            else
            {
                status = "HTTP/1.1 404 Not Found\r\n";
                body = "<html><body><h1>404 Not Found</h1></body></html>";
            }

            //Prepare body bytes and calculate content length
            byte[] bodyBytes = Encoding.UTF8.GetBytes(body);

            //Explicitly talk the HTTP protocol by building headers manually
            string headers =
                status +
                "Content-Type: text/html\r\n" +
                "Content-Length: " + bodyBytes.Length + "\r\n" +
                "Connection: close\r\n\r\n";

            //Write headers and body to the socket stream
            stream.Write(Encoding.ASCII.GetBytes(headers));
            stream.Write(bodyBytes);
        }
    }

    //Helper to calculate time based on IANA zone strings
    static DateTime GetTime(string zone)
    {
        DateTime utc = DateTime.UtcNow;
        TimeZoneInfo tz = TimeZoneInfo.FindSystemTimeZoneById(zone);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
    }

    //Generate the main interactive HTML page
    static string GenerateMainPage(string selectedCity)
    {
        StringBuilder sb = new StringBuilder();

        sb.Append("<!DOCTYPE html><html><head>");
        //Auto-refresh browser every 1 second
        sb.Append("<meta http-equiv='refresh' content='1'>");
        sb.Append("<title>COS 332 World Clock</title>");
        sb.Append("</head><body>");

        sb.Append("<h1>COS 332 Regional World Clock</h1>");

        //Get and display South African local time
        DateTime saTime = GetTime("Africa/Johannesburg");

        sb.Append("<h2>South Africa</h2>");
        sb.Append("<p>Pretoria / Johannesburg: " + saTime.ToString("HH:mm:ss") + "</p>");

        //Display specific city time if one was clicked
        if (selectedCity != null)
        {
            foreach (var region in regionalData)
            {
                foreach (var country in region.Value)
                {
                    if (country.Key == selectedCity)
                    {
                        DateTime time = GetTime(country.Value.Zone);

                        sb.Append("<h2>" + country.Value.City + "</h2>");
                        sb.Append("<p>" + country.Key + ": " + time.ToString("HH:mm:ss") + "</p>");
                    }
                }
            }
        }

        sb.Append("<h2>World Cities</h2><ul>");

        //Generate clickable links for each city
        foreach (var region in regionalData)
        {
            foreach (var country in region.Value)
            {
                sb.Append("<li>");
                sb.Append("<a href='/?city=" + country.Key + "'>");
                sb.Append(country.Key + " (" + country.Value.City + ")");
                sb.Append("</a></li>");
            }
        }

        sb.Append("</ul>");

        //Link to navigate to the regions dashboard
        sb.Append("<p><a href='/regions'>View Regional Dashboard</a></p>");

        sb.Append("</body></html>");

        return sb.ToString();
    }

    //Generate the color-coded regional dashboard
    static string GenerateRegionsPage()
    {
        StringBuilder sb = new StringBuilder();

        sb.Append("<!DOCTYPE html><html><head>");
        sb.Append("<meta http-equiv='refresh' content='1'>");

        //Add CSS styling for regions
        sb.Append("<style>");
        sb.Append("body{font-family:Arial;background:#f0f0f0;padding:20px;}");
        sb.Append(".region{padding:15px;margin-bottom:20px;border-radius:8px;border:1px solid #aaa;}");
        sb.Append(".city{margin-left:10px;margin-bottom:4px;}");
        sb.Append("</style>");

        sb.Append("<title>COS 332 Regional World Clock</title>");
        sb.Append("</head><body>");

        sb.Append("<h1>COS 332 Regional World Clock</h1>");

        //Build the Southern Africa section with specific branding
        string saColor = regionColors["Southern Africa"];
        sb.Append($"<div class='region' style='background:{saColor}'>");
        sb.Append("<h2>Southern Africa (South Africa)</h2>");

        string[] saCities = { "Pretoria", "Cape Town", "Durban", "Johannesburg" };
        DateTime saTime = GetTime("Africa/Johannesburg");

        foreach (var city in saCities)
            sb.Append($"<div class='city'><b>{city}:</b> {saTime:HH:mm:ss}</div>");

        sb.Append("</div>");

        //Build sections for all other global regions
        foreach (var region in regionalData)
        {
            //Fetch background colour for the current region
            string colour = regionColors.ContainsKey(region.Key) ? regionColors[region.Key] : "#ffffff";

            sb.Append($"<div class='region' style='background:{colour}'>");
            sb.Append($"<h2>{region.Key}</h2>");

            foreach (var country in region.Value)
            {
                DateTime time = GetTime(country.Value.Zone);
                sb.Append($"<div class='city'><b>{country.Key} ({country.Value.City}):</b> {time:HH:mm:ss}</div>");
            }

            sb.Append("</div>");
        }

        //Navigation link back to the city selection page
        sb.Append("<p><a href='/'>Back to Main Page</a></p>");

        sb.Append("</body></html>");

        return sb.ToString();
    }
}

// How to run
// dotnet run
// http://127.0.0.1:8080 click on link when generated
// ctr1 c to end it

//How to get md5 sum
// cd /home/miche/Networks332/Prac3
// dotnet build
// md5sum bin/Debug/net8.0/Prac3