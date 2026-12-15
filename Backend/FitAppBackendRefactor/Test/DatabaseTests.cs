using DiplomaFit.Data;
using DiplomaFit.Model.Entities;
using Microsoft.EntityFrameworkCore;

namespace DiplomaFit.Tests;

public abstract class DatabaseTests
{
    protected AppDbContext Db { get; private set; } = null!;

    [SetUp]
    public void OpenDatabase()
    {
        Db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=:memory:").Options);
        Db.Database.OpenConnection();
        Db.Database.EnsureCreated();
    }

    protected void AddUsers(params string[] names)
    {
        Db.Users.AddRange(names.Select(name => new User
        {
            Id = name, Name = name, Email = $"{name.ToLowerInvariant()}@example.org"
        }));
        Db.SaveChanges();
        Db.ChangeTracker.Clear();
    }

    [TearDown]
    public void CloseDatabase() => Db.Dispose();
}
