/*
Appointment.cs
Represents a single appointment entry.
Reused from Prac 2 and extended with a Person field for Prac 4.
Appointments are stored as pipe-delimited lines in a text file:
  id|date|time|person|description
*/

public class Appointment
{
    public int    Id          { get; set; }
    public string Date        { get; set; } = "";
    public string Time        { get; set; } = "";
    public string Person      { get; set; } = "";
    public string Description { get; set; } = "";

    // Converts the appointment into one line that gets written to the file
    public override string ToString() =>
        $"{Id}|{Escape(Date)}|{Escape(Time)}|{Escape(Person)}|{Escape(Description)}";

    // Reads one line from the file and turns it back into an Appointment object
    public static Appointment? FromString(string line)
    {
        string[] p = line.Split('|');

        if (p.Length < 5) return null;

        return new Appointment
        {
            Id          = int.TryParse(p[0], out int id) ? id : 0,
            Date        = Unescape(p[1]),
            Time        = Unescape(p[2]),
            Person      = Unescape(p[3]),
            // Rejoin the tail in case the description itself contained a pipe character
            Description = Unescape(string.Join("|", p[4..]))
        };
    }

    // Pipe characters inside a field value are escaped so they don't break the format
    private static string Escape(string s)   => s.Replace("|", "&#124;");
    private static string Unescape(string s) => s.Replace("&#124;", "|");
}