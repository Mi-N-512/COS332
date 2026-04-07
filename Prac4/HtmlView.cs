/*
HtmlView.cs
Builds all HTML 5 pages that the server sends to the browser.

Public methods, one per page:
  BuildHomePage()   card grid of all appointments
  BuildAddPage()    blank add form
  BuildEditPage()   pre-filled edit form
  BuildSearchPage() search input and results
  BuildErrorPage()  generic error display
*/

using System;
using System.Collections.Generic;
using System.Text;

public static class HtmlView
{
    // Builds the home page showing every appointment as a card
    public static string BuildHomePage(List<Appointment> appointments)
    {
        var sb = new StringBuilder();
        StartPage(sb, "Home – Appointment Manager");

        sb.Append("<div class='page-title'>\n");
        sb.Append("  <h1>All Appointments</h1>\n");
        sb.Append($"  <span class='badge'>{appointments.Count} total</span>\n");
        sb.Append("</div>\n");

        if (appointments.Count == 0)
        {
            sb.Append("<div class='empty-state'>\n");
            sb.Append("  <p>No appointments yet.</p>\n");
            sb.Append("  <a href='/add' class='btn btn-purple'>Add Your First Appointment</a>\n");
            sb.Append("</div>\n");
        }
        else
        {
            sb.Append("<div class='card-grid'>\n");
            foreach (Appointment a in appointments)
                AppendAppointmentCard(sb, a);
            sb.Append("</div>\n");
        }

        EndPage(sb);
        return sb.ToString();
    }

    // Builds the add appointment page with a blank form
    public static string BuildAddPage(string notice)
    {
        var sb = new StringBuilder();
        StartPage(sb, "Add Appointment");

        sb.Append("<div class='page-title'><h1>Add Appointment</h1></div>\n");

        if (!string.IsNullOrEmpty(notice))
            AppendNotice(sb, notice);

        sb.Append("<div class='form-card'>\n");
        sb.Append("  <form method='post' action='/add'>\n");
        AppendFormFields(sb, null);
        sb.Append("    <div class='form-actions'>\n");
        sb.Append("      <button type='submit' class='btn btn-purple'>Save Appointment</button>\n");
        sb.Append("      <a href='/' class='btn btn-ghost'>Cancel</a>\n");
        sb.Append("    </div>\n");
        sb.Append("  </form>\n");
        sb.Append("</div>\n");

        EndPage(sb);
        return sb.ToString();
    }

    // Builds the edit page with the form pre-filled from the existing appointment
    public static string BuildEditPage(Appointment appt, string notice)
    {
        var sb = new StringBuilder();
        StartPage(sb, $"Edit – {H(appt.Person)}");

        sb.Append($"<div class='page-title'><h1>Edit Appointment #{appt.Id}</h1></div>\n");

        if (!string.IsNullOrEmpty(notice))
            AppendNotice(sb, notice);

        sb.Append("<div class='form-card'>\n");
        sb.Append("  <form method='post' action='/edit'>\n");

        // The ID is sent back as a hidden field so the controller knows which record to update
        sb.Append($"    <input type='hidden' name='id' value='{appt.Id}'>\n");

        AppendFormFields(sb, appt);

        sb.Append("    <div class='form-actions'>\n");
        sb.Append("      <button type='submit' class='btn btn-purple'>Save Changes</button>\n");
        sb.Append("      <a href='/' class='btn btn-ghost'>Cancel</a>\n");
        sb.Append("    </div>\n");
        sb.Append("  </form>\n");
        sb.Append("</div>\n");

        EndPage(sb);
        return sb.ToString();
    }

    // Builds the search page with the keyword input and any matching results below it
    public static string BuildSearchPage(List<Appointment> results, string query)
    {
        var sb = new StringBuilder();
        StartPage(sb, "Search – Appointment Manager");

        sb.Append("<div class='page-title'><h1>Search Appointments</h1></div>\n");

        sb.Append("<div class='search-card'>\n");
        sb.Append("  <form method='get' action='/search'>\n");
        sb.Append("    <div class='search-row'>\n");
        sb.Append("      <input type='text' name='q' class='search-input'\n");
        sb.Append($"             value='{H(query)}' placeholder='Search by date, person, or description'>\n");
        sb.Append("      <button type='submit' class='btn btn-purple'>Search</button>\n");
        sb.Append("      <a href='/search' class='btn btn-ghost'>Clear</a>\n");
        sb.Append("    </div>\n");
        sb.Append("  </form>\n");
        sb.Append("</div>\n");

        if (!string.IsNullOrEmpty(query))
        {
            sb.Append($"<p class='results-label'>{results.Count} result(s) for &ldquo;{H(query)}&rdquo;</p>\n");

            if (results.Count == 0)
            {
                sb.Append("<div class='empty-state'><p>No appointments match your search.</p></div>\n");
            }
            else
            {
                sb.Append("<div class='card-grid'>\n");
                foreach (Appointment a in results)
                    AppendAppointmentCard(sb, a);
                sb.Append("</div>\n");
            }
        }

        EndPage(sb);
        return sb.ToString();
    }

    // Builds a simple error page used for 404s and bad requests
    public static string BuildErrorPage(string title, string message)
    {
        var sb = new StringBuilder();
        StartPage(sb, title);

        sb.Append("<div class='error-page'>\n");
        sb.Append($"  <h1 class='error-title'>{title}</h1>\n");
        sb.Append($"  <p class='error-msg'>{message}</p>\n");
        sb.Append("  <a href='/' class='btn btn-purple'>Back to Home</a>\n");
        sb.Append("</div>\n");

        EndPage(sb);
        return sb.ToString();
    }

    // Writes the DOCTYPE, head, and opening nav bar that every page shares
    private static void StartPage(StringBuilder sb, string pageTitle)
    {
        sb.Append("<!DOCTYPE html>\n");
        sb.Append("<html lang='en'>\n");
        sb.Append("<head>\n");
        sb.Append("  <meta charset='UTF-8'>\n");
        sb.Append("  <meta name='viewport' content='width=device-width, initial-scale=1.0'>\n");
        sb.Append($"  <title>{H(pageTitle)}</title>\n");
        sb.Append(BuildCss());
        sb.Append("</head>\n");
        sb.Append("<body>\n");
        // top navbar
        sb.Append("<nav class='navbar'>\n");
        sb.Append("  <a href='/' class='nav-brand'>Appointments</a>\n");
        sb.Append("  <div class='nav-links'>\n");
        sb.Append("    <a href='/'       class='nav-link'>Home</a>\n");
        sb.Append("    <a href='/add'    class='nav-link nav-add'>+ Add</a>\n");
        sb.Append("    <a href='/search' class='nav-link'>Search</a>\n");
        sb.Append("  </div>\n");
        sb.Append("</nav>\n");
        sb.Append("<main class='container'>\n");
    }

    // Closes the main container and body that StartPage opened
    private static void EndPage(StringBuilder sb)
    {
        sb.Append("</main>\n");
        sb.Append("</body>\n");
        sb.Append("</html>");
    }

    // Builds a single appointment card used on both the home and search pages 
    private static void AppendAppointmentCard(StringBuilder sb, Appointment a)
    {
        sb.Append("<div class='appt-card'>\n");
        sb.Append("  <div class='card-body'>\n");
        sb.Append($"    <div class='card-person'>{H(a.Person)}</div>\n");
        sb.Append("    <div class='card-meta'>\n");
        sb.Append($"      <span>{H(a.Date)}</span>\n");
        if (!string.IsNullOrEmpty(a.Time))
            sb.Append($"      <span>{H(a.Time)}</span>\n");
        sb.Append("    </div>\n");
        if (!string.IsNullOrEmpty(a.Description))
            sb.Append($"    <p class='card-desc'>{H(a.Description)}</p>\n");
        sb.Append("  </div>\n");

        sb.Append("  <div class='card-actions'>\n");
        sb.Append($"    <a href='/edit?id={a.Id}'   class='btn btn-edit'>Edit</a>\n");
        // Delete is a plain GET link, the server handles it and redirects back home
        sb.Append($"    <a href='/delete?id={a.Id}' class='btn btn-delete'>Delete</a>\n");
        sb.Append("  </div>\n");
        sb.Append("</div>\n");
    }

    /* Builds the four input fields shared between the add and edit forms.
    Passing null for the appt parameter produces an empty form for the add page.
    Passing an existing appointment pre-fills each field with its current value. */
    private static void AppendFormFields(StringBuilder sb, Appointment? appt)
    {
        sb.Append("<div class='form-grid'>\n");

        sb.Append("  <div class='field'>\n");
        sb.Append("    <label for='f-date'>Date <span class='req'>*</span></label>\n");
        sb.Append($"    <input type='date' id='f-date' name='date' required value='{H(appt?.Date ?? "")}'>\n");
        sb.Append("  </div>\n");

        sb.Append("  <div class='field'>\n");
        sb.Append("    <label for='f-time'>Time</label>\n");
        sb.Append($"    <input type='time' id='f-time' name='time' value='{H(appt?.Time ?? "")}'>\n");
        sb.Append("  </div>\n");

        sb.Append("  <div class='field'>\n");
        sb.Append("    <label for='f-person'>Person / With Whom <span class='req'>*</span></label>\n");
        sb.Append($"    <input type='text' id='f-person' name='person' required maxlength='100'\n");
        sb.Append($"           value='{H(appt?.Person ?? "")}' placeholder='e.g. Dr Smith'>\n");
        sb.Append("  </div>\n");

        sb.Append("  <div class='field'>\n");
        sb.Append("    <label for='f-desc'>Description</label>\n");
        sb.Append($"    <input type='text' id='f-desc' name='desc' maxlength='200'\n");
        sb.Append($"           value='{H(appt?.Description ?? "")}' placeholder='e.g. Annual check-up'>\n");
        sb.Append("  </div>\n");

        sb.Append("</div>\n");
    }

    // Writes a green success banner or a red error banner depending on the message prefix
    private static void AppendNotice(StringBuilder sb, string notice)
    {
        string cls = notice.StartsWith("ERROR") ? "notice error" : "notice success";
        sb.Append($"<div class='{cls}'>{H(notice)}</div>\n");
    }

    // Escapes characters that would break the HTML if a user typed them into a field
    private static string H(string s) => s
        .Replace("&",  "&amp;")
        .Replace("<",  "&lt;")
        .Replace(">",  "&gt;")
        .Replace("'",  "&#39;")
        .Replace("\"", "&quot;");

    // Returns the full inline CSS block that styles every page
    private static string BuildCss() => @"  <style>
    :root {
      --bg:           #0a0a0a;
      --surface:      #141414;
      --surface-2:    #1e1e1e;
      --border:       #2a2a2a;
      --purple:       #7c3aed;
      --purple-hover: #6d28d9;
      --purple-light: #a78bfa;
      --purple-dim:   #2d1b69;
      --text:         #e5e5e5;
      --text-muted:   #777777;
      --success-bg:   #0a1f14;
      --success-bdr:  #22c55e;
      --success-txt:  #4ade80;
      --error-bg:     #1f0a0a;
      --error-bdr:    #ef4444;
      --error-txt:    #f87171;
      --edit-color:   #0891b2;
      --edit-hover:   #0e7490;
      --del-color:    #dc2626;
      --del-hover:    #b91c1c;
    }

    *, *::before, *::after { box-sizing: border-box; margin: 0; padding: 0; }

    body {
      background: var(--bg);
      color: var(--text);
      font-family: system-ui, -apple-system, sans-serif;
      line-height: 1.6;
      min-height: 100vh;
    }

    .navbar {
      display: flex;
      align-items: center;
      justify-content: space-between;
      background: var(--surface);
      border-bottom: 1px solid var(--border);
      padding: .85rem 2rem;
      position: sticky;
      top: 0;
      z-index: 10;
    }
    .nav-brand {
      font-size: 1.1rem;
      font-weight: 700;
      color: var(--purple-light);
      text-decoration: none;
    }
    .nav-links { display: flex; gap: .5rem; }
    .nav-link {
      color: var(--text-muted);
      text-decoration: none;
      padding: .4rem .85rem;
      border-radius: 6px;
      font-size: .9rem;
    }
    .nav-link:hover { color: var(--text); background: var(--surface-2); }
    .nav-add {
      background: var(--purple-dim);
      color: var(--purple-light);
      font-weight: 600;
    }
    .nav-add:hover { background: var(--purple); color: #fff; }

    .container { max-width: 960px; margin: 0 auto; padding: 2rem 1.5rem; }

    .page-title {
      display: flex;
      align-items: center;
      gap: 1rem;
      margin-bottom: 1.5rem;
    }
    .page-title h1 { font-size: 1.5rem; font-weight: 700; }

    .badge {
      background: var(--purple-dim);
      color: var(--purple-light);
      padding: .2rem .7rem;
      border-radius: 999px;
      font-size: .8rem;
      font-weight: 600;
    }

    .notice {
      padding: .85rem 1.1rem;
      border-radius: 8px;
      margin-bottom: 1.2rem;
      font-weight: 500;
    }
    .notice.success {
      background: var(--success-bg);
      border: 1px solid var(--success-bdr);
      color: var(--success-txt);
    }
    .notice.error {
      background: var(--error-bg);
      border: 1px solid var(--error-bdr);
      color: var(--error-txt);
    }

    .card-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(260px, 1fr));
      gap: 1.2rem;
    }

    .appt-card {
      background: var(--surface);
      border: 1px solid var(--border);
      border-radius: 12px;
      overflow: hidden;
      display: flex;
      flex-direction: column;
      transition: border-color .2s, transform .15s;
    }
    .appt-card:hover { border-color: var(--purple); transform: translateY(-2px); }

    .card-body { padding: 1rem; flex: 1; }
    .card-person {
      font-size: 1.05rem;
      font-weight: 700;
      color: var(--purple-light);
      margin-bottom: .35rem;
    }
    .card-meta {
      display: flex;
      gap: .75rem;
      font-size: .82rem;
      color: var(--text-muted);
      margin-bottom: .5rem;
    }
    .card-desc { font-size: .88rem; color: var(--text-muted); }

    .card-actions {
      display: flex;
      gap: .5rem;
      padding: .75rem 1rem;
      border-top: 1px solid var(--border);
      background: var(--surface-2);
    }

    .form-card {
      background: var(--surface);
      border: 1px solid var(--border);
      border-radius: 12px;
      padding: 1.75rem;
    }
    .form-grid {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 1rem;
      margin-bottom: 1rem;
    }
    @media (max-width: 600px) { .form-grid { grid-template-columns: 1fr; } }

    .field { display: flex; flex-direction: column; gap: .35rem; }

    label {
      font-size: .82rem;
      font-weight: 600;
      color: var(--text-muted);
      text-transform: uppercase;
      letter-spacing: .04em;
    }
    .req { color: var(--error-txt); }

    input[type='text'],
    input[type='date'],
    input[type='time'] {
      background: var(--surface-2);
      border: 1px solid var(--border);
      color: var(--text);
      border-radius: 7px;
      padding: .5rem .75rem;
      font-size: .95rem;
      transition: border-color .15s, box-shadow .15s;
    }
    input[type='text']:focus,
    input[type='date']:focus,
    input[type='time']:focus {
      outline: none;
      border-color: var(--purple);
      box-shadow: 0 0 0 3px rgba(124,58,237,.25);
    }
    input[type='date']::-webkit-calendar-picker-indicator,
    input[type='time']::-webkit-calendar-picker-indicator {
      filter: invert(1) opacity(.5);
    }

    .form-actions { display: flex; gap: .75rem; margin-top: 1.5rem; }

    .btn {
      display: inline-block;
      padding: .5rem 1.1rem;
      border: none;
      border-radius: 7px;
      font-size: .875rem;
      font-weight: 600;
      cursor: pointer;
      text-decoration: none;
      transition: background .15s;
      line-height: 1.5;
    }
    .btn-purple { background: var(--purple); color: #fff; }
    .btn-purple:hover { background: var(--purple-hover); }
    .btn-ghost {
      background: var(--surface-2);
      color: var(--text-muted);
      border: 1px solid var(--border);
    }
    .btn-ghost:hover { color: var(--text); border-color: var(--text-muted); }
    .btn-edit   { background: var(--edit-color); color: #fff; flex: 1; text-align: center; }
    .btn-edit:hover   { background: var(--edit-hover); }
    .btn-delete { background: var(--del-color);  color: #fff; flex: 1; text-align: center; }
    .btn-delete:hover { background: var(--del-hover); }

    .search-card {
      background: var(--surface);
      border: 1px solid var(--border);
      border-radius: 12px;
      padding: 1.25rem 1.5rem;
      margin-bottom: 1.5rem;
    }
    .search-row { display: flex; gap: .75rem; align-items: center; }
    .search-input {
      flex: 1;
      background: var(--surface-2);
      border: 1px solid var(--border);
      color: var(--text);
      border-radius: 7px;
      padding: .5rem .9rem;
      font-size: .95rem;
    }
    .search-input:focus {
      outline: none;
      border-color: var(--purple);
      box-shadow: 0 0 0 3px rgba(124,58,237,.25);
    }
    .results-label { color: var(--text-muted); font-size: .88rem; margin-bottom: 1rem; }

    .empty-state {
      text-align: center;
      padding: 4rem 2rem;
      color: var(--text-muted);
    }
    .empty-state p { margin-bottom: 1.25rem; }

    .error-page { text-align: center; padding: 5rem 2rem; }
    .error-title { font-size: 2rem; color: var(--error-txt); margin-bottom: 1rem; }
    .error-msg   { color: var(--text-muted); margin-bottom: 2rem; }
  </style>
";
}