using Microsoft.Data.Sqlite;
using System.Text.Json;
using NF.Core;

namespace NF.Infrastructure;

public sealed record Entry(FiscalInvoice Invoice, string XmlPath, string? PdfPath, string Imported);
public sealed record StoredDocument(string Hash, string Key, string Path);

internal sealed class Catalog : IDisposable
{
    private readonly SqliteConnection db;
    public Catalog(string path)
    {
        db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        db.Open();
        Execute("PRAGMA foreign_keys=ON; PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL;");
        Execute("""
            CREATE TABLE IF NOT EXISTS invoices(
              key TEXT PRIMARY KEY, year INTEGER NOT NULL, json TEXT NOT NULL,
              xml TEXT NOT NULL, pdf TEXT, imported TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS documents(
              hash TEXT PRIMARY KEY, key TEXT NOT NULL REFERENCES invoices(key), path TEXT NOT NULL UNIQUE,
              original TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS dirty(year INTEGER PRIMARY KEY);
            """);
    }
    private SqliteCommand Command(string sql, SqliteTransaction? tx, params (string, object?)[] args)
    {
        var cmd = db.CreateCommand(); cmd.CommandText = sql; cmd.Transaction = tx;
        foreach(var (name,value) in args) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }
    private void Execute(string sql, SqliteTransaction? tx = null, params (string, object?)[] args)
    { using var cmd = Command(sql, tx, args); cmd.ExecuteNonQuery(); }
    private static Entry Read(SqliteDataReader r) => new(
        JsonSerializer.Deserialize<FiscalInvoice>(r.GetString(0)) ?? throw new InvalidDataException("Catálogo inválido."),
        r.GetString(1), r.IsDBNull(2) ? null : r.GetString(2), r.GetString(3));
    public Entry? Find(string key)
    {
        using var cmd = Command("SELECT json,xml,pdf,imported FROM invoices WHERE key=$key", null, ("$key",key));
        using var r = cmd.ExecuteReader(); return r.Read() ? Read(r) : null;
    }
    public StoredDocument? FindHash(string hash)
    {
        using var cmd = Command("SELECT hash,key,path FROM documents WHERE hash=$hash", null, ("$hash",hash));
        using var r = cmd.ExecuteReader(); return r.Read() ? new(r.GetString(0),r.GetString(1),r.GetString(2)) : null;
    }
    public void Add(FiscalInvoice invoice, string ext, string path, string hash, string original)
    {
        using var tx = db.BeginTransaction();
        if(ext==".xml")
            Execute("""
                INSERT INTO invoices VALUES($key,$year,$json,$path,NULL,$date)
                ON CONFLICT(key) DO UPDATE SET json=excluded.json, xml=excluded.xml
                WHERE invoices.xml=''
                """,tx,("$key",invoice.AccessKey),("$year",invoice.IssueDate.Year),
                ("$json",JsonSerializer.Serialize(invoice)),("$path",path),("$date",DateTimeOffset.UtcNow.ToString("O")));
        else
            Execute("""
                INSERT INTO invoices VALUES($key,$year,$json,'',$path,$date)
                ON CONFLICT(key) DO UPDATE SET pdf=excluded.pdf WHERE invoices.pdf IS NULL
                """,tx,("$key",invoice.AccessKey),("$year",invoice.IssueDate.Year),
                ("$json",JsonSerializer.Serialize(invoice)),("$path",path),("$date",DateTimeOffset.UtcNow.ToString("O")));
        Execute("INSERT INTO documents VALUES($hash,$key,$path,$original)",tx,("$hash",hash),
            ("$key",invoice.AccessKey),("$path",path),("$original",original));
        Execute("INSERT OR IGNORE INTO dirty VALUES($year)",tx,("$year",invoice.IssueDate.Year));
        tx.Commit();
    }
    public List<Entry> Entries(int? year=null)
    {
        using var cmd = Command("SELECT json,xml,pdf,imported FROM invoices WHERE $year IS NULL OR year=$year ORDER BY key",null,("$year",year));
        using var r=cmd.ExecuteReader(); var list=new List<Entry>(); while(r.Read()) list.Add(Read(r)); return list;
    }
    public List<int> DirtyYears()
    {
        using var cmd=Command("SELECT year FROM dirty ORDER BY year",null); using var r=cmd.ExecuteReader();
        var years=new List<int>(); while(r.Read()) years.Add(r.GetInt32(0)); return years;
    }
    public void MarkDirty(int year)=>Execute("INSERT OR IGNORE INTO dirty VALUES($year)",null,("$year",year));
    public void Clean(int year)=>Execute("DELETE FROM dirty WHERE year=$year",null,("$year",year));
    public void Dispose()=>db.Dispose();
}
