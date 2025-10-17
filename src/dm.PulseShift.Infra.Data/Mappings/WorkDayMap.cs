using dm.PulseShift.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dm.PulseShift.Infra.Data.Mappings;

public class WorkDayMap : IEntityTypeConfiguration<WorkDay>
{
    public void Configure(EntityTypeBuilder<WorkDay> builder)
    {
        builder.ToTable("WorkDays");
        builder.HasKey(wd => wd.Id);
        builder.Property(wd => wd.Id).ValueGeneratedOnAdd();
        builder.Property(wd => wd.Date)
            .IsRequired();
        builder.Property(wd => wd.ClockIn)
            .IsRequired();
        builder.Property(wd => wd.CreatedAt)
            .IsRequired();
        builder.Property(wd => wd.UpdatedAt)
            .IsRequired(false);
        builder.Ignore(wd => wd.TotalInSecondsRemaining);
    }
}