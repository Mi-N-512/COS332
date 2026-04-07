/*
AppointmentDatabase.cs
Handles all reading and writing of appointments to the text file.
Reused from Prac 2 with the same Load/Save pattern.
Extended with EditAppointment and Search for Prac 4.
*/

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public class AppointmentDatabase
{
    private readonly string _filePath = "appointments.txt";

    // The full list of appointments held in memory between requests
    private List<Appointment> _appointments;

    // Used to prevent two browser tabs from writing the file at the same time
    private readonly object _lock = new();

    // Loads existing appointments from the file as soon as the database is created
    public AppointmentDatabase()
    {
        _appointments = new List<Appointment>();
        LoadFromFile();
    }

    // Reads every line from the text file and populates the in-memory list
    private void LoadFromFile()
    {
        // Create the file if this is the first time the server has run
        if (!File.Exists(_filePath))
        {
            File.Create(_filePath).Close();
            return;
        }

        string[] lines = File.ReadAllLines(_filePath);

        foreach (string line in lines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            Appointment? appt = Appointment.FromString(line);
            if (appt != null) _appointments.Add(appt);
        }
    }

    // Writes the entire in-memory list back to the file
    private void SaveToFile()
    {
        lock (_lock)
        {
            List<string> lines = _appointments.Select(a => a.ToString()).ToList();
            File.WriteAllLines(_filePath, lines);
        }
    }

    // Assigns the next available ID, adds the appointment, and saves immediately
    public void AddAppointment(Appointment appt)
    {
        appt.Id = _appointments.Count > 0 ? _appointments[^1].Id + 1 : 1;
        _appointments.Add(appt);
        SaveToFile();
        Console.WriteLine($"[DB] Added: id={appt.Id} person={appt.Person}");
    }

    // Finds the appointment by ID, replaces it in the list, and saves
    public void EditAppointment(Appointment updated)
    {
        int idx = _appointments.FindIndex(a => a.Id == updated.Id);
        if (idx < 0) return;

        _appointments[idx] = updated;
        SaveToFile();
        Console.WriteLine($"[DB] Edited: id={updated.Id} person={updated.Person}");
    }

    // Removes the appointment with the given ID and saves
    public void DeleteAppointment(int id)
    {
        int removed = _appointments.RemoveAll(a => a.Id == id);
        if (removed > 0)
        {
            SaveToFile();
            Console.WriteLine($"[DB] Deleted: id={id}");
        }
    }

    // Returns the full list of appointments
    public List<Appointment> GetAllAppointments() => _appointments;

    // Returns appointments where the query matches any field, same approach as Prac 2 VIEW filter
    public List<Appointment> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return GetAllAppointments();

        string q = query.ToLowerInvariant();

        return _appointments.FindAll(a =>
            a.Date.ToLower().Contains(q)   ||
            a.Time.ToLower().Contains(q)   ||
            a.Person.ToLower().Contains(q) ||
            a.Description.ToLower().Contains(q));
    }
}