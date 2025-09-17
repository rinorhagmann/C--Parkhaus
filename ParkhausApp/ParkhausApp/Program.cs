using System;
using Microsoft.Data.SqlClient;

// -------------------- MAIN -------------------- //
class ParkhausApp
{
    static void Main(string[] args)
    {
        // Verbindungsstring zur SQL-Datenbank (SQL Server Container: "sqlserver")
        string connStr = "Server=sqlserver,1433;Database=Parkhaus;User Id=sa;Password=MeinSicheresPasswort123!;TrustServerCertificate=True;Encrypt=False;";

        // Repository für Ticket-Datenbankzugriffe
        TicketRepository repo = new TicketRepository(connStr);

        // Parkhaus mit Namen, Kapazität, Preis pro Minute und DB-Repo erstellen
        Parkhaus parkhaus = new Parkhaus("Zentrum", 10, 0.05, repo);

        Console.WriteLine("Willkommen im Parkhaus\n");
        bool running = true;

        // Hauptmenü-Schleife
        while (running)
        {
            Console.WriteLine("--- Menü ---");
            Console.WriteLine("1) Einfahren");
            Console.WriteLine("2) Bezahlen");
            Console.WriteLine("3) Ausfahren");
            Console.WriteLine("4) Freie Plätze anzeigen");
            Console.WriteLine("0) Beenden");
            Console.Write("> ");
            string input = Console.ReadLine().Trim();

            switch (input)
            {
                case "1": // Einfahren
                    Ticket t = parkhaus.TicketAusgeben();
                    if (t != null)
                    {
                        Console.WriteLine($"Ticket ausgegeben: ID {t.Id}");
                        parkhaus.Einfahrt.Oeffnen();
                    }
                    else Console.WriteLine("Parkhaus voll.");
                    break;

                case "2": // Bezahlen
                    Console.Write("Ticket-ID: ");
                    string idPay = Console.ReadLine().Trim();
                    Ticket payT = parkhaus.FindTicket(idPay);
                    if (payT == null)
                    {
                        Console.WriteLine("Unbekannte Ticket-ID.");
                        break;
                    }
                    // Betrag berechnen
                    double betrag = parkhaus.Zahlstation.Berechnen(payT);
                    Console.WriteLine($"Zu zahlen: {betrag:F2} CHF");
                    Console.Write("Jetzt bezahlen? (j/n) ");
                    if (Console.ReadLine().Trim().Equals("j", StringComparison.OrdinalIgnoreCase))
                    {
                        parkhaus.Zahlstation.Bezahlen(payT);    // Ticket-Objekt als bezahlt markieren
                        parkhaus.ZahlungRegistrieren(payT);     // In DB speichern
                        Console.WriteLine($"Bezahlt. Quittung: Ticket {payT.Id}");
                    }
                    break;

                case "3": // Ausfahren
                    Console.Write("Ticket-ID: ");
                    string idExit = Console.ReadLine().Trim();
                    Ticket exitT = parkhaus.FindTicket(idExit);
                    if (exitT == null)
                    {
                        Console.WriteLine("Unbekannte Ticket-ID.");
                        break;
                    }
                    if (exitT.IstBezahlt)
                    {
                        parkhaus.Ausfahrt.Oeffnen();      // Schranke öffnen
                        parkhaus.TicketBeenden(exitT);    // Ticket abschließen, DB aktualisieren
                        Console.WriteLine("Gute Fahrt!");
                    }
                    else Console.WriteLine("Bitte zuerst bezahlen.");
                    break;

                case "4": // Anzeige freie Plätze
                    parkhaus.Anzeige.Anzeigen(parkhaus.FreiePlaetze);
                    break;

                case "0": // Programm beenden
                    running = false;
                    break;

                default:
                    Console.WriteLine("Ungültige Eingabe.");
                    break;
            }

            Console.WriteLine();
        }
    }
}

// -------------------- DOMAIN -------------------- //

// Kernklasse Parkhaus
class Parkhaus
{
    private string name;              // Name des Parkhauses
    private int kapazitaet;           // Maximale Anzahl Plätze
    private int freiePlaetze;         // Aktuell freie Plätze
    private int nextId = 1;           // Laufende Ticket-ID
    private TicketRepository repo;    // DB-Repository für Tickets

    // Subsysteme des Parkhauses
    public Anzeigetafel Anzeige { get; } = new Anzeigetafel();
    public Schranke Einfahrt { get; } = new Schranke("Einfahrt");
    public Schranke Ausfahrt { get; } = new Schranke("Ausfahrt");
    public Zahlstation Zahlstation { get; }

    public Parkhaus(string name, int kapazitaet, double minutenPreis, TicketRepository repo)
    {
        this.name = name;
        this.kapazitaet = kapazitaet;
        this.freiePlaetze = kapazitaet;
        this.Zahlstation = new Zahlstation(minutenPreis);
        this.repo = repo;
    }

    // Gibt ein neues Ticket aus (falls Plätze frei sind)
    public Ticket TicketAusgeben()
    {
        if (freiePlaetze <= 0 || nextId > kapazitaet) return null;
        string id = nextId.ToString();
        nextId++;
        Ticket t = Ticket.Neu(id);
        freiePlaetze--;

        repo.InsertTicket(t);          // Ticket in DB speichern
        Anzeige.Anzeigen(freiePlaetze);

        return t;
    }

    // Registrierung einer Zahlung in DB
    public void ZahlungRegistrieren(Ticket t)
    {
        Console.WriteLine($"Zahlung registriert für Ticket {t.Id}");
        repo.UpdateTicket(t);
    }

    // Ticket beenden beim Ausfahren
    public void TicketBeenden(Ticket t)
    {
        t.Beenden();
        if (freiePlaetze < kapazitaet) freiePlaetze++;
        Anzeige.Anzeigen(freiePlaetze);
        repo.UpdateTicket(t); // DB aktualisieren
    }

    // Ticket nach ID aus der DB suchen
    public Ticket FindTicket(string id)
    {
        return repo.GetTicket(id);
    }

    // Zugriff auf freie Plätze
    public int FreiePlaetze => freiePlaetze;
}

// Ticket-Objekt (Domänenmodell)
public class Ticket
{
    public string Id { get; }
    public DateTime Start { get; }          // Startzeit (Einfahrt)
    public DateTime? Ende { get; set; }     // Endzeit (Ausfahrt)
    public bool IstBezahlt { get; set; }    // Zahlungsstatus

    private Ticket(string id)
    {
        Id = id;
        Start = DateTime.Now;
        IstBezahlt = false;
    }

    // Fabrikmethode für neue Tickets
    public static Ticket Neu(string id) => new Ticket(id);

    public void Bezahlen() => IstBezahlt = true;
    public void Beenden() => Ende = DateTime.Now;

    // Berechnung der Dauer seit Start bis zu einem Zeitpunkt
    public TimeSpan DauerBis(DateTime zeitpunkt)
    {
        if (zeitpunkt < Start) zeitpunkt = Start;
        return zeitpunkt - Start;
    }
}

// Preisberechnung und Zahlungslogik
class Zahlstation
{
    private double preisProMinute;
    public Zahlstation(double preisProMinute) => this.preisProMinute = preisProMinute;

    // Berechnet Parkgebühr anhand der Parkdauer
    public double Berechnen(Ticket t)
    {
        TimeSpan d = t.DauerBis(DateTime.Now);
        long minuten = Math.Max(1, (long)Math.Ceiling(d.TotalSeconds / 60.0)); // mindestens 1 Minute
        return minuten * preisProMinute;
    }

    // Markiert Ticket als bezahlt
    public void Bezahlen(Ticket t) => t.Bezahlen();
}

// Schrankensteuerung
class Schranke
{
    private string name;
    public Schranke(string name) => this.name = name;
    public void Oeffnen() => Console.WriteLine($"Schranke ({name}) öffnet.");
}

// Anzeige für freie Plätze
class Anzeigetafel
{
    public void Anzeigen(int freie) => Console.WriteLine($"Freie Plätze: {freie}");
}

// -------------------- DB REPO -------------------- //
// Zugriffsschicht für Tickets (CRUD-Operationen)
class TicketRepository
{
    private readonly string connectionString;
    public TicketRepository(string connectionString) => this.connectionString = connectionString;

    // Neues Ticket in DB einfügen
    public void InsertTicket(Ticket t)
    {
        using var conn = new SqlConnection(connectionString);
        conn.Open();
        string sql = "INSERT INTO Tickets (TicketId, Startzeit, Endzeit, Bezahlt) VALUES (@id, @start, @ende, @bezahlt)";
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@id", System.Data.SqlDbType.NVarChar).Value = t.Id;
        cmd.Parameters.Add("@start", System.Data.SqlDbType.DateTime2).Value = t.Start;
        cmd.Parameters.Add("@ende", System.Data.SqlDbType.DateTime2).Value = (object?)t.Ende ?? DBNull.Value;
        cmd.Parameters.Add("@bezahlt", System.Data.SqlDbType.Bit).Value = t.IstBezahlt;
        cmd.ExecuteNonQuery();
    }

    // Ticket nach ID aus DB lesen
    public Ticket GetTicket(string id)
    {
        using var conn = new SqlConnection(connectionString);
        conn.Open();
        string sql = "SELECT TicketId, Startzeit, Endzeit, Bezahlt FROM Tickets WHERE TicketId = @id";
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@id", System.Data.SqlDbType.NVarChar).Value = id;
        using var reader = cmd.ExecuteReader();
        if (reader.Read())
        {
            var ticket = Ticket.Neu(reader.GetString(0));
            ticket.Ende = reader.IsDBNull(2) ? null : reader.GetDateTime(2);
            ticket.IstBezahlt = reader.GetBoolean(3);
            return ticket;
        }
        return null;
    }

    // Ticket aktualisieren (Endzeit/Zahlstatus)
    public void UpdateTicket(Ticket t)
    {
        using var conn = new SqlConnection(connectionString);
        conn.Open();
        string sql = "UPDATE Tickets SET Endzeit = @ende, Bezahlt = @bezahlt WHERE TicketId = @id";
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@ende", System.Data.SqlDbType.DateTime2).Value = (object?)t.Ende ?? DBNull.Value;
        cmd.Parameters.Add("@bezahlt", System.Data.SqlDbType.Bit).Value = t.IstBezahlt;
        cmd.Parameters.Add("@id", System.Data.SqlDbType.NVarChar).Value = t.Id;
        cmd.ExecuteNonQuery();
    }
}
