/*
AppointmentController.cs
Sits between the HTTP server and the model/view layers.
Receives the parsed request details, calls the database, and returns
an HttpResponse containing either HTML or a redirect URL.

Pages handled:
  GET  /           home page showing all appointments
  GET  /add        blank add form
  POST /add        processes the add form submission
  GET  /edit?id=X  edit form pre-filled with existing data
  POST /edit       processes the edit form submission
  GET  /delete?id=X deletes the appointment and redirects home
  GET  /search     search form and results
*/

using System;
using System.Collections.Generic;
using System.Text;

// Returned by the controller to the server for every request.
// Uses init-only properties so only the relevant fields need to be set.
public record HttpResponse
{
    public int     StatusCode  { get; init; } = 200;
    public string  ContentType { get; init; } = "text/html";
    public string? Html        { get; init; } = null;

    // When set the server sends a 302 redirect to this URL instead of HTML
    public string? RedirectUrl { get; init; } = null;
}

public class AppointmentController
{
    private readonly AppointmentDatabase _db;

    public AppointmentController(AppointmentDatabase db)
    {
        _db = db;
    }

    // Entry point called by the server for every incoming GET or POST request
    public HttpResponse HandleRequest(
        string                     method,
        string                     path,
        Dictionary<string, string> queryParams,
        string                     formBody)
    {
        // The browser silently requests this on every page load, ignore it
        if (path == "/favicon.ico")
            return new HttpResponse { StatusCode = 404, Html = "" };

        // Match the request to the correct handler based on method and path
        return (method, path) switch
        {
            ("GET",  "/")       => GetHome(),
            ("GET",  "/add")    => GetAdd(""),
            ("POST", "/add")    => PostAdd(formBody),
            ("GET",  "/edit")   => GetEdit(queryParams),
            ("POST", "/edit")   => PostEdit(formBody),
            ("GET",  "/delete") => GetDelete(queryParams),
            ("GET",  "/search") => GetSearch(queryParams),
            _ => new HttpResponse
            {
                StatusCode = 404,
                Html       = HtmlView.BuildErrorPage("404 Not Found",
                                 $"The page <b>{path}</b> does not exist.")
            }
        };
    }

    // Loads all appointments and sends them to the home page view
    private HttpResponse GetHome() =>
        new HttpResponse { Html = HtmlView.BuildHomePage(_db.GetAllAppointments()) };

    // Shows the blank add form, with an optional error or success message
    private HttpResponse GetAdd(string notice) =>
        new HttpResponse { Html = HtmlView.BuildAddPage(notice) };

    // Reads the submitted add form, validates it, saves to the database, then redirects home
    private HttpResponse PostAdd(string formBody)
    {
        Dictionary<string, string> fields = ParseFormBody(formBody);

        string date   = fields.GetValueOrDefault("date",   "").Trim();
        string time   = fields.GetValueOrDefault("time",   "").Trim();
        string person = fields.GetValueOrDefault("person", "").Trim();
        string desc   = fields.GetValueOrDefault("desc",   "").Trim();

        if (string.IsNullOrEmpty(date))
            return GetAdd("ERROR: Date is required.");
        if (string.IsNullOrEmpty(person))
            return GetAdd("ERROR: Person is required.");

        _db.AddAppointment(new Appointment
        {
            Date        = date,
            Time        = time,
            Person      = person,
            Description = desc
        });

        // Redirect after a successful POST so refreshing the page doesn't resubmit the form
        return new HttpResponse { RedirectUrl = "/" };
    }

    // Looks up the appointment by ID and shows the edit form pre-filled with its data
    private HttpResponse GetEdit(Dictionary<string, string> qp)
    {
        if (!qp.TryGetValue("id", out string? raw) || !int.TryParse(raw, out int id))
            return new HttpResponse
            {
                StatusCode = 400,
                Html       = HtmlView.BuildErrorPage("Bad Request", "Missing or invalid ID.")
            };

        Appointment? appt = _db.GetAllAppointments().Find(a => a.Id == id);
        if (appt == null)
            return new HttpResponse
            {
                StatusCode = 404,
                Html       = HtmlView.BuildErrorPage("Not Found",
                                 $"Appointment #{id} does not exist.")
            };

        return new HttpResponse { Html = HtmlView.BuildEditPage(appt, "") };
    }

    // Reads the submitted edit form, validates it, updates the database, then redirects home
    private HttpResponse PostEdit(string formBody)
    {
        Dictionary<string, string> fields = ParseFormBody(formBody);

        // The appointment ID is passed back as a hidden field in the form
        if (!fields.TryGetValue("id", out string? rawId) ||
            !int.TryParse(rawId, out int id))
            return new HttpResponse
            {
                StatusCode = 400,
                Html       = HtmlView.BuildErrorPage("Bad Request", "Missing appointment ID.")
            };

        Appointment? existing = _db.GetAllAppointments().Find(a => a.Id == id);
        if (existing == null)
            return new HttpResponse
            {
                StatusCode = 404,
                Html       = HtmlView.BuildErrorPage("Not Found",
                                 $"Appointment #{id} does not exist.")
            };

        string date   = fields.GetValueOrDefault("date",   "").Trim();
        string time   = fields.GetValueOrDefault("time",   "").Trim();
        string person = fields.GetValueOrDefault("person", "").Trim();
        string desc   = fields.GetValueOrDefault("desc",   "").Trim();

        if (string.IsNullOrEmpty(date))
            return new HttpResponse { Html = HtmlView.BuildEditPage(existing,
                "ERROR: Date is required.") };
        if (string.IsNullOrEmpty(person))
            return new HttpResponse { Html = HtmlView.BuildEditPage(existing,
                "ERROR: Person is required.") };

        existing.Date        = date;
        existing.Time        = time;
        existing.Person      = person;
        existing.Description = desc;

        _db.EditAppointment(existing);

        return new HttpResponse { RedirectUrl = "/" };
    }

    // Deletes the appointment with the given ID and redirects home
    private HttpResponse GetDelete(Dictionary<string, string> qp)
    {
        if (qp.TryGetValue("id", out string? raw) && int.TryParse(raw, out int id))
            _db.DeleteAppointment(id);

        return new HttpResponse { RedirectUrl = "/" };
    }

    // Runs a search across all fields and passes the results to the search view
    private HttpResponse GetSearch(Dictionary<string, string> qp)
    {
        string            q       = qp.GetValueOrDefault("q", "");
        List<Appointment> results = _db.Search(q);
        return new HttpResponse { Html = HtmlView.BuildSearchPage(results, q) };
    }

    /* Parses an application/x-www-form-urlencoded body string into a dictionary.
    This is the standard format browsers use when submitting a form with method="post".
    Each key=value pair is separated by & and values are percent-encoded. */
    private static Dictionary<string, string> ParseFormBody(string body)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(body)) return result;

        foreach (string pair in body.Split('&'))
        {
            int eq = pair.IndexOf('=');
            if (eq < 0) continue;

            string key = UrlDecode(pair[..eq]);
            string val = UrlDecode(pair[(eq + 1)..]);

            if (!string.IsNullOrEmpty(key)) result[key] = val;
        }

        return result;
    }

    // Decodes a URL-encoded string: replaces + with space then handles %xx sequences
    private static string UrlDecode(string s) =>
        Uri.UnescapeDataString(s.Replace("+", " "));
}