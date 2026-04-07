using System;

// Class used to get and set appointments using date , time and description
public class Appointment
{
    public string Date { get; set; }
    public string Time { get; set; }
    public string Description { get; set; }

    // Converts appointment to a line in the text file
    public override string ToString()
    {
        return $"{Date}|{Time}|{Description}";
    }

    // Creates an Appointment object from a line in the text file
    public static Appointment FromString(string line)
    {
        string[] parts = line.Split('|');
        if (parts.Length == 3)
        {
            return new Appointment { Date = parts[0], Time = parts[1], Description = parts[2] };
        }
        return null;
    }
}