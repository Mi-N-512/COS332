using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

//Class used to create a database of appointments using a text file
public class AppointmentDatabase
{
    private readonly string _filePath = "appointments.txt";
    private List<Appointment> _appointments;

    // creates a new instance of the database
    public AppointmentDatabase()
    {
        _appointments = new List<Appointment>();
        LoadFromFile();
    }

    //Loads data from DB
    private void LoadFromFile()
    {
        // Check if file exists
        if (!File.Exists(_filePath))
        {
            File.Create(_filePath).Close();
            return;
        }

        string[] lines = File.ReadAllLines(_filePath);
        foreach (string line in lines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var appt = Appointment.FromString(line);
            if (appt != null) _appointments.Add(appt);
        }
    }

    private void SaveToFile()
    {
        // Persist the entire list to the text file
        List<string> lines = _appointments.Select(a => a.ToString()).ToList();
        File.WriteAllLines(_filePath, lines);
    }

    public void AddAppointment(Appointment appt)
    {
        _appointments.Add(appt);
        SaveToFile(); // Save immediately after addition
    }

    public void DeleteAppointment(string description)
    {
        // Remove all appointments matching the description
        int removedCount = _appointments.RemoveAll(a => a.Description.Equals(description, StringComparison.OrdinalIgnoreCase));
        
        if (removedCount > 0)
        {
            SaveToFile(); // Save immediately if something was deleted
        }
    }

    public List<Appointment> GetAllAppointments()
    {
        return _appointments;
    }
}