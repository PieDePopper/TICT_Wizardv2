using Microsoft.EntityFrameworkCore;
using TICT_Wizardv2.Models;

namespace TICT_Wizardv2.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<User> Users => Set<User>();
        public DbSet<Conversation> Conversations => Set<Conversation>();
        public DbSet<Knowledgebase> Knowledgebases => Set<Knowledgebase>();
        public DbSet<Project> Projects => Set<Project>();
        public DbSet<Feedback> Feedbacks => Set<Feedback>();
        public DbSet<Question> Questions => Set<Question>();
        public DbSet<Answer> Answers => Set<Answer>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // User - Conversation (1:N)
            modelBuilder.Entity<Conversation>()
                .HasOne(c => c.User)
                .WithMany(u => u.Conversations)
                .HasForeignKey(c => c.UserId);

            // Conversation - Knowledgebase (1:1)
            modelBuilder.Entity<Knowledgebase>()
                .HasOne(k => k.Conversation)
                .WithOne(c => c.Knowledgebase)
                .HasForeignKey<Knowledgebase>(k => k.ConversationId);

            // Conversation - Project (1:N)
            modelBuilder.Entity<Project>()
                .HasOne(p => p.Conversation)
                .WithMany(c => c.Projects)
                .HasForeignKey(p => p.ConversationId);

            // Conversation - Feedback (1:N)
            modelBuilder.Entity<Feedback>()
                .HasOne(f => f.Conversation)
                .WithMany(c => c.Feedbacks)
                .HasForeignKey(f => f.ConversationId);

            // Conversation - Question (1:N)
            modelBuilder.Entity<Question>()
                .HasOne(q => q.Conversation)
                .WithMany(c => c.Questions)
                .HasForeignKey(q => q.ConversationId);

            // Question - Answer (1:1)
            modelBuilder.Entity<Answer>()
                .HasOne(a => a.Question)
                .WithOne(q => q.Answer)
                .HasForeignKey<Answer>(a => a.QuestionId);
        }
    }
}
