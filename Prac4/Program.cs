/*
Program.cs
Entry point for the application.
Wires up the three MVC layers and starts the HTTP server
code is reused and updated from previous pracs

How to run:
  cd ~/Networks332/Prac4
  dotnet run
  Open browser at http://127.0.0.1:8080

How to get the MD5 digest for submission:
  dotnet build
  md5sum bin/Debug/net8.0/Prac4
*/

class Program
{
    // Port 8080 is used instead of 80 (Linux reserves ports below 1024)
    const int PORT = 8080;

    static void Main()
    {
        AppointmentDatabase   db         = new AppointmentDatabase();
        AppointmentController controller = new AppointmentController(db);
        HttpServer            server     = new HttpServer(PORT, controller);

        server.Start();
    }
}