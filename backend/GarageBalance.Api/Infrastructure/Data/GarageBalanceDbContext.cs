using System.Text.Json;
using GarageBalance.Api.Application.Audit;
using GarageBalance.Api.Domain.Audit;
using GarageBalance.Api.Domain.Common;
using GarageBalance.Api.Domain.Dictionaries;
using GarageBalance.Api.Domain.Finance;
using GarageBalance.Api.Domain.Import;
using GarageBalance.Api.Domain.Integrations;
using GarageBalance.Api.Domain.Releases;
using GarageBalance.Api.Domain.Reports;
using GarageBalance.Api.Domain.Settings;
using GarageBalance.Api.Domain.Storage;
using GarageBalance.Api.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace GarageBalance.Api.Infrastructure.Data;

public sealed class GarageBalanceDbContext(DbContextOptions<GarageBalanceDbContext> options) : DbContext(options), IAuditEventStore
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<AppRole> Roles => Set<AppRole>();
    public DbSet<AppUserRole> UserRoles => Set<AppUserRole>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<Owner> Owners => Set<Owner>();
    public DbSet<OwnerAdditionalPhone> OwnerAdditionalPhones => Set<OwnerAdditionalPhone>();
    public DbSet<Garage> Garages => Set<Garage>();
    public DbSet<GaragePeopleCountPeriod> GaragePeopleCountPeriods => Set<GaragePeopleCountPeriod>();
    public DbSet<GarageTariffAssignment> GarageTariffAssignments => Set<GarageTariffAssignment>();
    public DbSet<SupplierGroup> SupplierGroups => Set<SupplierGroup>();
    public DbSet<SupplierServiceAssignment> SupplierServiceAssignments => Set<SupplierServiceAssignment>();
    public DbSet<SupplierService> SupplierServices => Set<SupplierService>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<SupplierContact> SupplierContacts => Set<SupplierContact>();
    public DbSet<StaffDepartment> StaffDepartments => Set<StaffDepartment>();
    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();
    public DbSet<StaffSalaryRatePeriod> StaffSalaryRatePeriods => Set<StaffSalaryRatePeriod>();
    public DbSet<StaffEmploymentPeriod> StaffEmploymentPeriods => Set<StaffEmploymentPeriod>();
    public DbSet<IncomeType> IncomeTypes => Set<IncomeType>();
    public DbSet<ExpenseType> ExpenseTypes => Set<ExpenseType>();
    public DbSet<Tariff> Tariffs => Set<Tariff>();
    public DbSet<MeasurementUnit> MeasurementUnits => Set<MeasurementUnit>();
    public DbSet<ChargeServiceSetting> ChargeServiceSettings => Set<ChargeServiceSetting>();
    public DbSet<ChargeServiceTariffVersion> ChargeServiceTariffVersions => Set<ChargeServiceTariffVersion>();
    public DbSet<IrregularPayment> IrregularPayments => Set<IrregularPayment>();
    public DbSet<FeeCampaign> FeeCampaigns => Set<FeeCampaign>();
    public DbSet<FeeCampaignGarage> FeeCampaignGarages => Set<FeeCampaignGarage>();
    public DbSet<FinancialOperation> FinancialOperations => Set<FinancialOperation>();
    public DbSet<ExpensePaymentBatch> ExpensePaymentBatches => Set<ExpensePaymentBatch>();
    public DbSet<Accrual> Accruals => Set<Accrual>();
    public DbSet<AccrualPaymentAllocation> AccrualPaymentAllocations => Set<AccrualPaymentAllocation>();
    public DbSet<SupplierAccrual> SupplierAccruals => Set<SupplierAccrual>();
    public DbSet<StaffSalaryAdjustment> StaffSalaryAdjustments => Set<StaffSalaryAdjustment>();
    public DbSet<CashBankTransfer> CashBankTransfers => Set<CashBankTransfer>();
    public DbSet<CashBankBalanceOperation> CashBankBalanceOperations => Set<CashBankBalanceOperation>();
    public DbSet<OpeningBalanceAdjustment> OpeningBalanceAdjustments => Set<OpeningBalanceAdjustment>();
    public DbSet<MeterReading> MeterReadings => Set<MeterReading>();
    public DbSet<MeterDevice> MeterDevices => Set<MeterDevice>();
    public DbSet<GarageMeterConnection> GarageMeterConnections => Set<GarageMeterConnection>();
    public DbSet<Fund> Funds => Set<Fund>();
    public DbSet<FundOperation> FundOperations => Set<FundOperation>();
    public DbSet<GarageReportQuickList> GarageReportQuickLists => Set<GarageReportQuickList>();
    public DbSet<GarageReportQuickListGarage> GarageReportQuickListGarages => Set<GarageReportQuickListGarage>();
    public DbSet<AccessImportRun> AccessImportRuns => Set<AccessImportRun>();
    public DbSet<AccessImportRunLogEntry> AccessImportRunLogEntries => Set<AccessImportRunLogEntry>();
    public DbSet<AccessImportRowFingerprint> AccessImportRowFingerprints => Set<AccessImportRowFingerprint>();
    public DbSet<AccessImportQuarantineItem> AccessImportQuarantineItems => Set<AccessImportQuarantineItem>();
    public DbSet<AccessImportCreatedRecord> AccessImportCreatedRecords => Set<AccessImportCreatedRecord>();
    public DbSet<IntegrationSecretSetting> IntegrationSecretSettings => Set<IntegrationSecretSetting>();
    public DbSet<ApplicationSetting> ApplicationSettings => Set<ApplicationSetting>();
    public DbSet<AppReleaseRecord> AppReleases => Set<AppReleaseRecord>();
    public DbSet<StorageObject> StorageObjects => Set<StorageObject>();
    public DbSet<StorageObjectReplica> StorageObjectReplicas => Set<StorageObjectReplica>();
    public DbSet<StorageTransferJob> StorageTransferJobs => Set<StorageTransferJob>();

    void IAuditEventStore.Add(AuditEvent auditEvent)
    {
        Set<AuditEvent>().Add(auditEvent);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RotateOptimisticConcurrencyVersions();
        NormalizeAuditEventRelatedFields();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        RotateOptimisticConcurrencyVersions();
        NormalizeAuditEventRelatedFields();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.ToTable("app_users");
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Email).HasMaxLength(320).IsRequired();
            entity.Property(user => user.NormalizedEmail).HasMaxLength(320).IsRequired();
            entity.Property(user => user.DisplayName).HasMaxLength(200).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(500).IsRequired();
            entity.Property(user => user.SessionVersion).HasDefaultValue(1L);
            entity.Property(user => user.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.HasIndex(user => user.NormalizedEmail).IsUnique();
        });

        modelBuilder.Entity<ApplicationSetting>(entity =>
        {
            entity.ToTable("application_settings");
            entity.HasKey(setting => setting.Id);
            entity.Property(setting => setting.Key).HasMaxLength(160).IsRequired();
            entity.Property(setting => setting.JsonValue).HasColumnType("jsonb");
            entity.Property(setting => setting.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.HasIndex(setting => setting.Key).IsUnique();
        });

        modelBuilder.Entity<AppReleaseRecord>(entity =>
        {
            entity.ToTable("app_releases");
            entity.HasKey(release => release.ReleaseId);
            entity.Property(release => release.ReleaseId).HasMaxLength(180);
            entity.Property(release => release.Version).HasMaxLength(80).IsRequired();
            entity.Property(release => release.Title).HasMaxLength(300).IsRequired();
            entity.Property(release => release.Summary).HasMaxLength(2000).IsRequired();
            entity.Property(release => release.ItemsJson).HasColumnType("jsonb").IsRequired();
            entity.HasIndex(release => release.Version).IsUnique();
            entity.HasIndex(release => new { release.IsPublished, release.PublishedAt });
        });

        modelBuilder.Entity<AppRole>(entity =>
        {
            entity.ToTable("app_roles");
            entity.HasKey(role => role.Id);
            entity.Property(role => role.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.Property(role => role.Code).HasMaxLength(100).IsRequired();
            entity.Property(role => role.Name).HasMaxLength(200).IsRequired();
            entity.Property(role => role.Permissions)
                .HasConversion(
                    permissions => JsonSerializer.Serialize(permissions, (JsonSerializerOptions?)null),
                    json => JsonSerializer.Deserialize<List<string>>(json, (JsonSerializerOptions?)null) ?? new List<string>())
                .Metadata.SetValueComparer(new ValueComparer<List<string>>(
                    (left, right) => left != null && right != null && left.SequenceEqual(right),
                    value => value.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode(StringComparison.Ordinal))),
                    value => value.ToList()));
            entity.HasIndex(role => role.Code).IsUnique();
        });

        modelBuilder.Entity<AppUserRole>(entity =>
        {
            entity.ToTable("app_user_roles");
            entity.HasKey(item => new { item.UserId, item.RoleId });
            entity.HasOne(item => item.User)
                .WithMany(user => user.UserRoles)
                .HasForeignKey(item => item.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(item => item.Role)
                .WithMany(role => role.UserRoles)
                .HasForeignKey(item => item.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditEvent>(entity =>
        {
            entity.ToTable("audit_events");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Action).HasMaxLength(120).IsRequired();
            entity.Property(item => item.Section).HasMaxLength(80);
            entity.Property(item => item.ActionKind).HasMaxLength(40);
            entity.Property(item => item.EntityType).HasMaxLength(120).IsRequired();
            entity.Property(item => item.EntityId).HasMaxLength(120);
            entity.Property(item => item.EntityDisplayName).HasMaxLength(256);
            entity.Property(item => item.RelatedGarageId).HasMaxLength(120);
            entity.Property(item => item.RelatedGarageNumber).HasMaxLength(80);
            entity.Property(item => item.RelatedAccountingMonth).HasMaxLength(32);
            entity.Property(item => item.RelatedCounterpartyId).HasMaxLength(120);
            entity.Property(item => item.RelatedCounterpartyName).HasMaxLength(256);
            entity.Property(item => item.RelatedDocumentId).HasMaxLength(120);
            entity.Property(item => item.RelatedDocumentNumber).HasMaxLength(120);
            entity.Property(item => item.Summary).HasMaxLength(1000).IsRequired();
            entity.Property(item => item.SearchText)
                .HasComputedColumnSql(
                    """
                    lower(
                        coalesce("Action", '') || ' ' ||
                        coalesce("EntityType", '') || ' ' ||
                        coalesce("EntityId", '') || ' ' ||
                        coalesce("EntityDisplayName", '') || ' ' ||
                        coalesce("RelatedGarageId", '') || ' ' ||
                        coalesce("RelatedGarageNumber", '') || ' ' ||
                        coalesce("RelatedAccountingMonth", '') || ' ' ||
                        coalesce("RelatedCounterpartyId", '') || ' ' ||
                        coalesce("RelatedCounterpartyName", '') || ' ' ||
                        coalesce("RelatedDocumentId", '') || ' ' ||
                        coalesce("RelatedDocumentNumber", '') || ' ' ||
                        coalesce("Summary", '')
                    )
                    """,
                    stored: true);
            entity.HasIndex(item => item.CreatedAtUtc);
            entity.HasIndex(item => item.ActorUserId);
            entity.HasIndex(item => item.Section);
            entity.HasIndex(item => item.ActionKind);
            entity.HasIndex(item => new { item.EntityType, item.EntityId });
            entity.HasIndex(item => new { item.Section, item.ActionKind, item.CreatedAtUtc });
            entity.HasIndex(item => item.RelatedGarageId);
            entity.HasIndex(item => item.RelatedGarageNumber);
            entity.HasIndex(item => item.RelatedAccountingMonth);
            entity.HasIndex(item => item.RelatedCounterpartyId);
            entity.HasIndex(item => item.RelatedCounterpartyName);
            entity.HasIndex(item => item.RelatedDocumentId);
            entity.HasIndex(item => item.RelatedDocumentNumber);
        });

        modelBuilder.Entity<Owner>(entity =>
        {
            entity.ToTable("owners");
            entity.HasKey(owner => owner.Id);
            entity.Property(owner => owner.LastName).HasMaxLength(120).IsRequired();
            entity.Property(owner => owner.FirstName).HasMaxLength(120).IsRequired();
            entity.Property(owner => owner.MiddleName).HasMaxLength(120);
            entity.Property(owner => owner.Phone).HasMaxLength(80);
            entity.Property(owner => owner.Address).HasMaxLength(500);
            entity.Property(owner => owner.MeterNotes).HasMaxLength(1000);
            entity.HasIndex(owner => new { owner.LastName, owner.FirstName, owner.MiddleName });
            entity.HasIndex(owner => owner.Phone);
        });

        modelBuilder.Entity<StorageObject>(entity =>
        {
            entity.ToTable("storage_objects");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.TenantId).HasMaxLength(64).IsRequired();
            entity.Property(item => item.DataClass).HasConversion<string>().HasMaxLength(40).IsRequired();
            entity.Property(item => item.LogicalKey).HasMaxLength(1024).IsRequired();
            entity.Property(item => item.PolicyId).HasMaxLength(64).IsRequired();
            entity.Property(item => item.State).HasConversion<string>().HasMaxLength(40).IsRequired();
            entity.Property(item => item.Sha256).HasMaxLength(64).IsRequired();
            entity.Property(item => item.OriginalFileName).HasMaxLength(512).IsRequired();
            entity.Property(item => item.ContentType).HasMaxLength(160);
            entity.Property(item => item.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.HasIndex(item => new { item.TenantId, item.DataClass, item.OperationId }).IsUnique();
            entity.HasIndex(item => new { item.TenantId, item.DataClass, item.LogicalKey }).IsUnique();
            entity.HasIndex(item => new { item.State, item.UpdatedAtUtc });
            entity.HasIndex(item => new { item.PolicyId, item.PolicyRevision });
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_storage_objects_generation", "\"CommittedGeneration\" >= 0");
                table.HasCheckConstraint("CK_storage_objects_size", "\"SizeBytes\" >= 0");
            });
        });

        modelBuilder.Entity<StorageObjectReplica>(entity =>
        {
            entity.ToTable("storage_object_replicas");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.DestinationId).HasMaxLength(64).IsRequired();
            entity.Property(item => item.FailureDomain).HasMaxLength(64).IsRequired();
            entity.Property(item => item.NativeLocator).HasMaxLength(2048).IsRequired();
            entity.Property(item => item.ProviderVersionId).HasMaxLength(512);
            entity.Property(item => item.State).HasConversion<string>().HasMaxLength(40).IsRequired();
            entity.Property(item => item.Sha256).HasMaxLength(64);
            entity.Property(item => item.ProviderChecksum).HasMaxLength(512);
            entity.Property(item => item.LastErrorCategory).HasMaxLength(80);
            entity.Property(item => item.LastError).HasMaxLength(1000);
            entity.Property(item => item.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.HasIndex(item => new { item.StorageObjectId, item.DestinationId, item.Generation }).IsUnique();
            entity.HasIndex(item => new { item.DestinationId, item.State, item.UpdatedAtUtc });
            entity.HasIndex(item => new { item.State, item.LastVerifiedAtUtc });
            entity.HasOne(item => item.StorageObject)
                .WithMany(item => item.Replicas)
                .HasForeignKey(item => item.StorageObjectId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("CK_storage_object_replicas_generation", "\"Generation\" > 0"));
        });

        modelBuilder.Entity<StorageTransferJob>(entity =>
        {
            entity.ToTable("storage_transfer_jobs");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.DestinationId).HasMaxLength(64).IsRequired();
            entity.Property(item => item.Kind).HasConversion<string>().HasMaxLength(40).IsRequired();
            entity.Property(item => item.State).HasConversion<string>().HasMaxLength(40).IsRequired();
            entity.Property(item => item.IdempotencyKey).HasMaxLength(240).IsRequired();
            entity.Property(item => item.LeaseOwner).HasMaxLength(160);
            entity.Property(item => item.LastErrorCategory).HasMaxLength(80);
            entity.Property(item => item.LastError).HasMaxLength(1000);
            entity.Property(item => item.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.HasIndex(item => item.IdempotencyKey).IsUnique();
            entity.HasIndex(item => new { item.State, item.DueAtUtc, item.LeaseExpiresAtUtc });
            entity.HasIndex(item => new { item.DestinationId, item.State, item.DueAtUtc });
            entity.HasOne(item => item.StorageObject)
                .WithMany(item => item.Jobs)
                .HasForeignKey(item => item.StorageObjectId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(item => item.StorageObjectReplica)
                .WithMany(item => item.Jobs)
                .HasForeignKey(item => item.StorageObjectReplicaId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_storage_transfer_jobs_generation", "\"Generation\" > 0");
                table.HasCheckConstraint("CK_storage_transfer_jobs_attempts", "\"AttemptCount\" >= 0 AND \"MaximumAttempts\" > 0");
            });
        });

        modelBuilder.Entity<OwnerAdditionalPhone>(entity =>
        {
            entity.ToTable("owner_additional_phones");
            entity.HasKey(phone => phone.Id);
            entity.Property(phone => phone.Phone).HasMaxLength(80).IsRequired();
            entity.Property(phone => phone.SortOrder).IsRequired();
            entity.Property(phone => phone.CreatedAtUtc).IsRequired();
            entity.HasIndex(phone => phone.Phone);
            entity.HasIndex(phone => new { phone.OwnerId, phone.Phone }).IsUnique();
            entity.HasIndex(phone => new { phone.OwnerId, phone.IsArchived, phone.SortOrder });
            entity.HasOne(phone => phone.Owner)
                .WithMany(owner => owner.AdditionalPhones)
                .HasForeignKey(phone => phone.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Garage>(entity =>
        {
            entity.ToTable("garages");
            entity.HasKey(garage => garage.Id);
            entity.Property(garage => garage.Number).HasMaxLength(80).IsRequired();
            entity.Property(garage => garage.StartingBalance).HasPrecision(18, 2);
            entity.Property(garage => garage.StartingOverdueDebt).HasPrecision(18, 2);
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_garages_StartingOverdueDebt",
                "\"StartingOverdueDebt\" IS NULL OR (CAST(\"StartingOverdueDebt\" AS NUMERIC) >= 0 AND CAST(\"StartingOverdueDebt\" AS NUMERIC) <= CASE WHEN CAST(\"StartingBalance\" AS NUMERIC) > 0 THEN CAST(\"StartingBalance\" AS NUMERIC) ELSE 0 END)"));
            entity.Property(garage => garage.InitialWaterMeterValue).HasPrecision(18, 3);
            entity.Property(garage => garage.InitialElectricityMeterValue).HasPrecision(18, 3);
            if (Database.IsNpgsql())
            {
                entity.ToTable(table => table.HasCheckConstraint(
                    "CK_garages_AccountingStartMonth",
                    "\"AccountingStartMonth\" IS NULL OR (EXTRACT(DAY FROM \"AccountingStartMonth\") = 1 AND \"AccountingStartMonth\" >= DATE '1900-01-01' AND \"AccountingStartMonth\" <= DATE '9999-12-01')"));
            }
            entity.Property(garage => garage.Comment).HasMaxLength(1000);
            entity.Property(garage => garage.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.HasIndex(garage => garage.Number).IsUnique().HasFilter("\"IsArchived\" = false");
            entity.HasIndex(garage => garage.OwnerId);
            entity.HasOne(garage => garage.Owner)
                .WithMany(owner => owner.Garages)
                .HasForeignKey(garage => garage.OwnerId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<GaragePeopleCountPeriod>(entity =>
        {
            entity.ToTable("garage_people_count_periods", table => table.HasCheckConstraint(
                "CK_garage_people_count_periods_PeopleCount", "\"PeopleCount\" >= 0 AND \"PeopleCount\" <= 1000"));
            entity.HasKey(period => new { period.GarageId, period.EffectiveFrom });
            entity.HasOne<Garage>().WithMany().HasForeignKey(period => period.GarageId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SupplierGroup>(entity =>
        {
            entity.ToTable("supplier_groups");
            entity.HasKey(group => group.Id);
            entity.Property(group => group.Name).HasMaxLength(200).IsRequired();
            entity.HasIndex(group => group.Name).IsUnique().HasFilter("\"IsArchived\" = false");
        });

        modelBuilder.Entity<SupplierServiceAssignment>(entity =>
        {
            entity.ToTable("supplier_service_assignments");
            entity.HasKey(assignment => new { assignment.SupplierId, assignment.SupplierServiceId });
            entity.HasIndex(assignment => new { assignment.SupplierId, assignment.ExpenseTypeId }).IsUnique().HasFilter("\"IsArchived\" = FALSE");
            entity.HasOne(assignment => assignment.Supplier).WithMany(supplier => supplier.AdditionalServices)
                .HasForeignKey(assignment => assignment.SupplierId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(assignment => assignment.SupplierService).WithMany()
                .HasForeignKey(assignment => assignment.SupplierServiceId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(assignment => assignment.ExpenseType).WithMany()
                .HasForeignKey(assignment => assignment.ExpenseTypeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(assignment => assignment.ExpenseFund).WithMany()
                .HasForeignKey(assignment => assignment.ExpenseFundId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SupplierService>(entity =>
        {
            entity.ToTable("supplier_services");
            entity.HasKey(service => service.Id);
            entity.Property(service => service.Name).HasMaxLength(200).IsRequired();
            entity.Property(service => service.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.HasIndex(service => service.Name).IsUnique().HasFilter("\"IsArchived\" = false");
        });

        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.ToTable("suppliers");
            entity.HasKey(supplier => supplier.Id);
            entity.Property(supplier => supplier.Name).HasMaxLength(240).IsRequired();
            entity.Property(supplier => supplier.Inn).HasMaxLength(20);
            entity.Property(supplier => supplier.LegalAddress).HasMaxLength(500);
            entity.Property(supplier => supplier.ContactPerson).HasMaxLength(200);
            entity.Property(supplier => supplier.Phone).HasMaxLength(80);
            entity.Property(supplier => supplier.Email).HasMaxLength(320);
            entity.Property(supplier => supplier.StartingBalance).HasPrecision(18, 2);
            entity.Property(supplier => supplier.StartingDebt).HasPrecision(18, 2);
            entity.Property(supplier => supplier.Comment).HasMaxLength(1000);
            entity.Property(supplier => supplier.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.HasIndex(supplier => supplier.Name);
            entity.HasIndex(supplier => new { supplier.GroupId, supplier.Name }).IsUnique().HasFilter("\"IsArchived\" = false");
            entity.HasIndex(supplier => supplier.Inn);
            entity.HasIndex(supplier => supplier.ContactPerson);
            entity.HasIndex(supplier => supplier.GroupId);
            entity.HasIndex(supplier => supplier.SupplierServiceId);
            entity.HasIndex(supplier => supplier.ChargeServiceSettingId);
            entity.HasIndex(supplier => supplier.ExpenseTypeId);
            entity.HasIndex(supplier => supplier.ExpenseFundId);
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_suppliers_StartingDebt",
                "\"StartingDebt\" IS NULL OR (CAST(\"StartingDebt\" AS NUMERIC) = CASE WHEN CAST(\"StartingBalance\" AS NUMERIC) > 0 THEN CAST(\"StartingBalance\" AS NUMERIC) ELSE 0 END)"));
            entity.HasOne(supplier => supplier.Group)
                .WithMany(group => group.Suppliers)
                .HasForeignKey(supplier => supplier.GroupId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(supplier => supplier.SupplierService)
                .WithMany()
                .HasForeignKey(supplier => supplier.SupplierServiceId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(supplier => supplier.ChargeServiceSetting)
                .WithMany()
                .HasForeignKey(supplier => supplier.ChargeServiceSettingId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(supplier => supplier.ExpenseType)
                .WithMany()
                .HasForeignKey(supplier => supplier.ExpenseTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(supplier => supplier.ExpenseFund)
                .WithMany()
                .HasForeignKey(supplier => supplier.ExpenseFundId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<OpeningBalanceAdjustment>(entity =>
        {
            entity.ToTable("opening_balance_adjustments");
            entity.HasKey(adjustment => adjustment.Id);
            entity.Property(adjustment => adjustment.TargetKind).HasMaxLength(20).IsRequired();
            entity.Property(adjustment => adjustment.PreviousAmount).HasPrecision(18, 2);
            entity.Property(adjustment => adjustment.NewAmount).HasPrecision(18, 2);
            entity.Property(adjustment => adjustment.PreviousOverdueDebt).HasPrecision(18, 2);
            entity.Property(adjustment => adjustment.NewOverdueDebt).HasPrecision(18, 2);
            entity.Property(adjustment => adjustment.Reason).HasMaxLength(1000).IsRequired();
            entity.HasIndex(adjustment => new { adjustment.TargetKind, adjustment.TargetId, adjustment.EffectiveDate });
            entity.HasIndex(adjustment => adjustment.CreatedByUserId);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(adjustment => adjustment.CreatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<SupplierContact>(entity =>
        {
            entity.ToTable("supplier_contacts");
            entity.HasKey(contact => contact.Id);
            entity.Property(contact => contact.FullName).HasMaxLength(200).IsRequired();
            entity.Property(contact => contact.Position).HasMaxLength(160);
            entity.Property(contact => contact.Phone).HasMaxLength(80);
            entity.Property(contact => contact.Email).HasMaxLength(320);
            entity.Property(contact => contact.Status).HasMaxLength(40).IsRequired();
            entity.Property(contact => contact.Comment).HasMaxLength(1000);
            entity.HasIndex(contact => contact.SupplierId);
            entity.HasIndex(contact => contact.FullName);
            entity.HasIndex(contact => contact.Phone);
            entity.HasIndex(contact => contact.Email);
            entity.HasIndex(contact => contact.Status);
            entity.HasOne(contact => contact.Supplier)
                .WithMany()
                .HasForeignKey(contact => contact.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StaffDepartment>(entity =>
        {
            entity.ToTable("staff_departments");
            entity.HasKey(department => department.Id);
            entity.Property(department => department.Name).HasMaxLength(200).IsRequired();
            entity.HasIndex(department => department.Name).IsUnique().HasFilter("\"IsArchived\" = false");
        });

        modelBuilder.Entity<StaffMember>(entity =>
        {
            entity.ToTable("staff_members");
            entity.HasKey(member => member.Id);
            entity.Property(member => member.FullName).HasMaxLength(200).IsRequired();
            entity.Property(member => member.Rate).HasPrecision(18, 2);
            entity.HasIndex(member => member.FullName);
            entity.HasIndex(member => member.DepartmentId);
            entity.HasOne(member => member.Department)
                .WithMany(department => department.StaffMembers)
                .HasForeignKey(member => member.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StaffSalaryRatePeriod>(entity =>
        {
            entity.ToTable("staff_salary_rate_periods");
            entity.HasKey(period => period.Id);
            entity.Property(period => period.Rate).HasPrecision(18, 2);
            entity.HasIndex(period => new { period.StaffMemberId, period.EffectiveFrom, period.IsMonthOverride }).IsUnique();
            entity.ToTable(table => table.HasCheckConstraint("CK_staff_salary_rate_periods_Rate", "\"Rate\" >= 0"));
            entity.HasOne(period => period.StaffMember)
                .WithMany(member => member.SalaryRatePeriods)
                .HasForeignKey(period => period.StaffMemberId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StaffEmploymentPeriod>(entity =>
        {
            entity.ToTable("staff_employment_periods");
            entity.HasKey(period => period.Id);
            entity.HasIndex(period => new { period.StaffMemberId, period.EffectiveFrom }).IsUnique();
            entity.HasIndex(period => period.StaffMemberId)
                .IsUnique()
                .HasFilter("\"EffectiveTo\" IS NULL");
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_staff_employment_periods_Dates",
                "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\""));
            entity.HasOne(period => period.StaffMember)
                .WithMany(member => member.EmploymentPeriods)
                .HasForeignKey(period => period.StaffMemberId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IncomeType>(entity =>
        {
            entity.ToTable("income_types");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(200).IsRequired();
            entity.Property(item => item.Code).HasMaxLength(80);
            if (Database.IsNpgsql())
            {
                entity.ToTable(table =>
                {
                    table.HasCheckConstraint(
                        "CK_income_types_Code_Format",
                        "\"Code\" IS NULL OR \"Code\" ~ '^[a-z][a-z0-9_]*$'");
                    table.HasCheckConstraint(
                        "CK_income_types_Reserved_Code_System_Only",
                        "\"IsSystem\" OR \"Code\" IS NULL OR \"Code\" <> ALL (ARRAY['water','trash','electricity','membership','target','entry','connection','outdoor_lighting','penalty','notice','fee_campaign','other_payments','other_income','debt_transfer'])");
                });
            }
            entity.HasIndex(item => item.Name).IsUnique().HasFilter("\"IsArchived\" = false");
            entity.HasIndex(item => item.Code).IsUnique().HasFilter("\"Code\" IS NOT NULL AND \"IsArchived\" = false");
            entity.HasIndex(item => item.DestinationFundId);
            entity.HasOne(item => item.DestinationFund)
                .WithMany()
                .HasForeignKey(item => item.DestinationFundId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExpenseType>(entity =>
        {
            entity.ToTable("expense_types");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(200).IsRequired();
            entity.Property(item => item.Code).HasMaxLength(80);
            if (Database.IsNpgsql())
            {
                entity.ToTable(table =>
                {
                    table.HasCheckConstraint(
                        "CK_expense_types_Code_Format",
                        "\"Code\" IS NULL OR \"Code\" ~ '^[a-z][a-z0-9_]*$'");
                    table.HasCheckConstraint(
                        "CK_expense_types_Reserved_Code_System_Only",
                        "\"IsSystem\" OR \"Code\" IS NULL OR \"Code\" <> ALL (ARRAY['electricity','trash_removal','water_supply','bank','legal','salary','other','penalty'])");
                });
            }
            entity.HasIndex(item => item.Name).IsUnique().HasFilter("\"IsArchived\" = false");
            entity.HasIndex(item => item.Code).IsUnique().HasFilter("\"Code\" IS NOT NULL AND \"IsArchived\" = false");
        });

        modelBuilder.Entity<Tariff>(entity =>
        {
            entity.ToTable("tariffs");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(200).IsRequired();
            entity.Property(item => item.CalculationBase).HasMaxLength(80).IsRequired();
            entity.Property(item => item.Rate).HasPrecision(18, 4);
            entity.Property(item => item.ElectricityFirstThreshold).HasPrecision(18, 4);
            entity.Property(item => item.ElectricitySecondThreshold).HasPrecision(18, 4);
            entity.Property(item => item.ElectricityFirstTierName).HasMaxLength(120);
            entity.Property(item => item.ElectricitySecondTierName).HasMaxLength(120);
            entity.Property(item => item.ElectricityThirdTierName).HasMaxLength(120);
            entity.Property(item => item.ElectricityFirstRate).HasPrecision(18, 4);
            entity.Property(item => item.ElectricitySecondRate).HasPrecision(18, 4);
            entity.Property(item => item.ElectricityThirdRate).HasPrecision(18, 4);
            entity.Property(item => item.ElectricityTiersJson).HasColumnType("jsonb");
            entity.Property(item => item.Comment).HasMaxLength(1000);
            entity.Property(item => item.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.HasIndex(item => new { item.Name, item.EffectiveFrom }).IsUnique().HasFilter("\"IsArchived\" = false");
            entity.HasIndex(item => item.CalculationBase);
            entity.HasIndex(item => item.EffectiveFrom);
            entity.HasIndex(item => new { item.CalculationBase, item.EffectiveFrom })
                .HasFilter("\"IsArchived\" = false");
        });

        modelBuilder.Entity<ChargeServiceSetting>(entity =>
        {
            entity.ToTable("charge_service_settings");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(200).IsRequired();
            entity.Property(item => item.UnitName).HasMaxLength(40);
            entity.Property(item => item.MeterKind).HasMaxLength(40);
            entity.Property(item => item.AppliesToSelectedGarages).HasDefaultValue(false);
            entity.Property(item => item.GarageIds)
                .HasColumnType(Database.IsNpgsql() ? "uuid[]" : "TEXT")
                .HasDefaultValueSql(Database.IsNpgsql() ? "ARRAY[]::uuid[]" : "'[]'");
            entity.Property(item => item.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.HasIndex(item => item.Name).IsUnique().HasFilter("\"IsArchived\" = false");
            entity.HasIndex(item => item.IsRegular);
            entity.HasIndex(item => item.IsMetered);
            entity.HasIndex(item => item.MeterKind);
            entity.HasIndex(item => item.HasTieredTariff);
            entity.HasIndex(item => item.IncomeTypeId);
            entity.HasIndex(item => item.TariffId);
            entity.HasIndex(item => new { item.IsRegular, item.IsMetered, item.TariffId })
                .HasFilter("\"IsArchived\" = false");
            entity.HasOne(item => item.IncomeType)
                .WithMany()
                .HasForeignKey(item => item.IncomeTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.Tariff)
                .WithMany()
                .HasForeignKey(item => item.TariffId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<IrregularPayment>(entity =>
        {
            entity.ToTable("irregular_payments");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(200).IsRequired();
            entity.Property(item => item.Amount).HasPrecision(18, 2);
            entity.HasIndex(item => item.Name).IsUnique().HasFilter("\"IsArchived\" = false");
            entity.HasIndex(item => item.IsActive);
        });

        modelBuilder.Entity<FeeCampaign>(entity =>
        {
            entity.ToTable("fee_campaigns");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(200).IsRequired();
            entity.Property(item => item.Goal).HasMaxLength(500);
            entity.Property(item => item.ContributionAmount).HasPrecision(18, 2);
            entity.Property(item => item.TargetAmount).HasPrecision(18, 2);
            entity.Property(item => item.ClosureComment).HasMaxLength(1000);
            entity.HasIndex(item => item.Name).IsUnique().HasFilter("\"IsArchived\" = false");
            entity.HasIndex(item => item.IncomeTypeId);
            entity.HasIndex(item => item.StartsOn);
            entity.HasIndex(item => item.IsArchived);
            entity.HasIndex(item => item.ClosedAtUtc);
            entity.HasOne(item => item.IncomeType)
                .WithMany()
                .HasForeignKey(item => item.IncomeTypeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FeeCampaignGarage>(entity =>
        {
            entity.ToTable("fee_campaign_garages");
            entity.HasKey(item => new { item.FeeCampaignId, item.GarageId });
            entity.HasIndex(item => item.GarageId);
            entity.HasOne(item => item.FeeCampaign)
                .WithMany(item => item.ParticipantGarages)
                .HasForeignKey(item => item.FeeCampaignId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(item => item.Garage)
                .WithMany()
                .HasForeignKey(item => item.GarageId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExpensePaymentBatch>(entity =>
        {
            entity.ToTable("expense_payment_batches");
            entity.HasKey(batch => batch.Id);
            entity.Property(batch => batch.RequestHash).HasMaxLength(64).IsRequired();
            entity.HasOne<AppUser>().WithMany().HasForeignKey(batch => batch.ActorUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(batch => new { batch.ActorUserId, batch.CreatedAtUtc });
        });
        modelBuilder.Entity<ExpensePaymentBatchOperation>(entity =>
        {
            entity.ToTable("expense_payment_batch_operations");
            entity.HasKey(item => new { item.BatchId, item.OperationId });
            entity.HasIndex(item => item.OperationId).IsUnique();
            entity.HasOne(item => item.Batch).WithMany(batch => batch.Operations)
                .HasForeignKey(item => item.BatchId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.Operation).WithMany()
                .HasForeignKey(item => item.OperationId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FinancialOperation>(entity =>
        {
            entity.ToTable("financial_operations");
            entity.HasKey(operation => operation.Id);
            entity.Property(operation => operation.OperationKind).HasMaxLength(20).IsRequired();
            entity.Property(operation => operation.ExpensePaymentType).HasMaxLength(30);
            entity.Property(operation => operation.ExpensePaymentSource).HasMaxLength(20);
            entity.Property(operation => operation.CounterpartyName).HasMaxLength(200);
            entity.Property(operation => operation.Amount).HasPrecision(18, 2);
            entity.Property(operation => operation.DocumentNumber).HasMaxLength(120);
            // Server-generated prefixes and cancellation history extend the bounded user comment.
            entity.Property(operation => operation.Comment).HasColumnType("text");
            entity.Property(operation => operation.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.HasIndex(operation => operation.OperationDate);
            entity.HasIndex(operation => operation.AccountingMonth);
            entity.HasIndex(operation => operation.OperationKind);
            entity.HasIndex(operation => operation.ReceiptBatchId);
            entity.HasIndex(operation => operation.ExpensePaymentType);
            entity.HasIndex(operation => operation.ExpensePaymentSource);
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_financial_operations_ExpensePaymentType",
                "\"ExpensePaymentType\" IS NULL OR \"ExpensePaymentType\" IN ('with_receipt', 'without_receipt')"));
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_financial_operations_ExpensePaymentSource",
                "\"ExpensePaymentSource\" IS NULL OR \"ExpensePaymentSource\" IN ('bank', 'cash')"));
            entity.HasIndex(operation => new { operation.IsCanceled, operation.OperationKind });
            entity.HasIndex(operation => new { operation.OperationKind, operation.OperationDate, operation.Id })
                .IsDescending(false, true, false)
                .HasFilter("\"IsCanceled\" = false");
            entity.HasIndex(operation => new { operation.GarageId, operation.IncomeTypeId, operation.OperationDate, operation.CreatedAtUtc })
                .HasFilter("\"IsCanceled\" = false AND \"OperationKind\" = 'income'");
            entity.HasIndex(operation => new { operation.OperationKind, operation.OperationDate, operation.DocumentNumber })
                .IsUnique()
                .HasFilter("\"IsCanceled\" = false AND \"DocumentNumber\" IS NOT NULL");
            entity.HasIndex(operation => operation.GarageId);
            entity.HasIndex(operation => operation.SupplierId);
            entity.HasIndex(operation => operation.StaffMemberId);
            entity.HasIndex(operation => operation.ExpenseFundId);
            entity.HasIndex(operation => operation.FeeCampaignId);
            entity.HasIndex(operation => operation.IrregularPaymentId);
            entity.HasIndex(operation => operation.TargetAccrualId);
            entity.HasOne(operation => operation.Garage)
                .WithMany()
                .HasForeignKey(operation => operation.GarageId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(operation => operation.IncomeType)
                .WithMany()
                .HasForeignKey(operation => operation.IncomeTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(operation => operation.Supplier)
                .WithMany()
                .HasForeignKey(operation => operation.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(operation => operation.StaffMember)
                .WithMany()
                .HasForeignKey(operation => operation.StaffMemberId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(operation => operation.ExpenseType)
                .WithMany()
                .HasForeignKey(operation => operation.ExpenseTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(operation => operation.FeeCampaign)
                .WithMany()
                .HasForeignKey(operation => operation.FeeCampaignId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(operation => operation.IrregularPayment)
                .WithMany()
                .HasForeignKey(operation => operation.IrregularPaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(operation => operation.TargetAccrual)
                .WithMany()
                .HasForeignKey(operation => operation.TargetAccrualId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(operation => operation.ExpenseFund)
                .WithMany()
                .HasForeignKey(operation => operation.ExpenseFundId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Accrual>(entity =>
        {
            entity.ToTable("accruals");
            entity.HasKey(accrual => accrual.Id);
            entity.Property(accrual => accrual.Amount).HasPrecision(18, 2);
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_accruals_AccountingYear_Range",
                "\"AccountingYear\" IS NULL OR (\"AccountingYear\" >= 1900 AND \"AccountingYear\" <= 9999)"));
            entity.Property(accrual => accrual.DueDateReviewReason).HasMaxLength(80);
            entity.Property(accrual => accrual.Source).HasMaxLength(40).IsRequired();
            entity.Property(accrual => accrual.Basis).HasMaxLength(200);
            entity.Property(accrual => accrual.Comment).HasColumnType("text");
            entity.Property(accrual => accrual.CalculationDetailsJson).HasColumnType("jsonb");
            entity.Property(accrual => accrual.CalculationMeterKind).HasMaxLength(80);
            entity.HasIndex(accrual => accrual.AccountingMonth);
            entity.HasIndex(accrual => accrual.DueDate);
            entity.HasIndex(accrual => accrual.OverdueFromDate);
            entity.HasIndex(accrual => new { accrual.GarageId, accrual.OverdueFromDate, accrual.IsCanceled });
            entity.HasIndex(accrual => new { accrual.DueDateNeedsReview, accrual.AccountingMonth });
            entity.HasIndex(accrual => accrual.GarageId);
            entity.HasIndex(accrual => accrual.IncomeTypeId);
            entity.HasIndex(accrual => accrual.IrregularPaymentId);
            entity.HasIndex(accrual => accrual.FeeCampaignId);
            entity.HasIndex(accrual => accrual.TariffId);
            entity.HasIndex(accrual => new { accrual.GarageId, accrual.AccountingMonth, accrual.RequiresMeterReading });
            entity.HasIndex(accrual => new { accrual.GarageId, accrual.IncomeTypeId, accrual.AccountingYear, accrual.IsCanceled });
            entity.HasIndex(accrual => new { accrual.GarageId, accrual.IncomeTypeId, accrual.DueDate, accrual.CreatedAtUtc })
                .HasFilter("\"IsCanceled\" = false AND \"DueDateNeedsReview\" = false");
            entity.HasIndex(accrual => new { accrual.AccountingMonth, accrual.GarageId, accrual.Id })
                .IsDescending(true, false, false)
                .HasFilter("\"IsCanceled\" = false");
            entity.HasIndex(accrual => new { accrual.GarageId, accrual.IncomeTypeId, accrual.AccountingMonth, accrual.Source })
                .IsUnique()
                .HasFilter("\"IsCanceled\" = false AND \"Source\" = 'regular' AND \"IrregularPaymentId\" IS NULL AND \"FeeCampaignId\" IS NULL AND \"Basis\" IS NULL");
            entity.HasIndex(accrual => new { accrual.GarageId, accrual.IrregularPaymentId, accrual.AccountingMonth })
                .IsUnique()
                .HasFilter("\"IsCanceled\" = false AND \"Source\" = 'regular' AND \"IrregularPaymentId\" IS NOT NULL");
            entity.HasIndex(accrual => new { accrual.GarageId, accrual.FeeCampaignId })
                .IsUnique()
                .HasFilter("\"IsCanceled\" = false AND \"FeeCampaignId\" IS NOT NULL");
            entity.HasOne(accrual => accrual.Garage)
                .WithMany()
                .HasForeignKey(accrual => accrual.GarageId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(accrual => accrual.IncomeType)
                .WithMany()
                .HasForeignKey(accrual => accrual.IncomeTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(accrual => accrual.IrregularPayment)
                .WithMany()
                .HasForeignKey(accrual => accrual.IrregularPaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(accrual => accrual.FeeCampaign)
                .WithMany()
                .HasForeignKey(accrual => accrual.FeeCampaignId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(accrual => accrual.Tariff)
                .WithMany()
                .HasForeignKey(accrual => accrual.TariffId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MeasurementUnit>(entity =>
        {
            entity.ToTable("measurement_units");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(40).IsRequired();
            entity.HasIndex(item => item.Name).HasFilter("\"IsArchived\" = false");
        });

        modelBuilder.Entity<AccrualPaymentAllocation>(entity =>
        {
            entity.ToTable(
                "accrual_payment_allocations",
                table =>
                {
                    table.HasCheckConstraint("CK_accrual_payment_allocations_Amount_Positive", "\"Amount\" > 0");
                    table.HasCheckConstraint("CK_accrual_payment_allocations_Source", "(\"FinancialOperationId\" IS NULL) <> (\"CreditAccrualId\" IS NULL)");
                });
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Amount).HasPrecision(18, 2);
            entity.HasIndex(item => new { item.FinancialOperationId, item.AccrualId })
                .IsUnique()
                .HasFilter("\"IsActive\" = true");
            entity.HasIndex(item => item.AccrualId);
            entity.HasIndex(item => new { item.CreditAccrualId, item.AccrualId }).IsUnique()
                .HasFilter("\"IsActive\" = true AND \"CreditAccrualId\" IS NOT NULL");
            entity.HasOne(item => item.CreditAccrual).WithMany().HasForeignKey(item => item.CreditAccrualId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(item => new { item.AccrualId, item.FinancialOperationId })
                .HasFilter("\"IsActive\" = true");
            entity.HasOne(item => item.FinancialOperation)
                .WithMany()
                .HasForeignKey(item => item.FinancialOperationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(item => item.Accrual)
                .WithMany()
                .HasForeignKey(item => item.AccrualId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SupplierAccrual>(entity =>
        {
            entity.ToTable("supplier_accruals");
            entity.HasKey(accrual => accrual.Id);
            entity.Property(accrual => accrual.Amount).HasPrecision(18, 2);
            entity.Property(accrual => accrual.Source).HasMaxLength(40).IsRequired();
            entity.Property(accrual => accrual.DocumentNumber).HasMaxLength(120);
            entity.Property(accrual => accrual.Comment).HasColumnType("text");
            entity.HasIndex(accrual => accrual.AccountingMonth);
            entity.HasIndex(accrual => accrual.SupplierId);
            entity.HasIndex(accrual => accrual.ExpenseTypeId);
            entity.HasIndex(accrual => accrual.ExpenseFundId);
            entity.HasIndex(accrual => accrual.SourceFinancialOperationId).IsUnique();
            entity.HasIndex(accrual => new { accrual.AccountingMonth, accrual.SupplierId, accrual.Id })
                .IsDescending(true, false, false)
                .HasFilter("\"IsCanceled\" = false");
            entity.HasIndex(accrual => new { accrual.SupplierId, accrual.ExpenseTypeId, accrual.AccountingMonth, accrual.Source, accrual.DocumentNumber })
                .IsUnique()
                .HasFilter("\"IsCanceled\" = false AND \"Source\" = 'regular'");
            entity.HasOne(accrual => accrual.Supplier)
                .WithMany()
                .HasForeignKey(accrual => accrual.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(accrual => accrual.ExpenseType)
                .WithMany()
                .HasForeignKey(accrual => accrual.ExpenseTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(accrual => accrual.ExpenseFund)
                .WithMany()
                .HasForeignKey(accrual => accrual.ExpenseFundId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(accrual => accrual.SourceFinancialOperation)
                .WithMany()
                .HasForeignKey(accrual => accrual.SourceFinancialOperationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<GarageMeterConnection>(entity =>
        {
            entity.ToTable("garage_meter_connections", table => table.HasCheckConstraint(
                "CK_garage_meter_connections_period", "\"ClosedOn\" IS NULL OR \"ClosedOn\" >= \"ConnectedOn\""));
            entity.HasKey(connection => connection.Id);
            entity.Property(connection => connection.MeterKind).HasMaxLength(40).IsRequired();
            entity.Property(connection => connection.Version).IsConcurrencyToken();
            entity.HasIndex(connection => new { connection.GarageId, connection.MeterKind })
                .IsUnique().HasFilter("\"ClosedOn\" IS NULL");
            entity.HasIndex(connection => new { connection.GarageId, connection.MeterKind, connection.ConnectedOn });
            entity.HasOne(connection => connection.Garage).WithMany().HasForeignKey(connection => connection.GarageId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(connection => connection.BaselineMeterDevice).WithMany().HasForeignKey(connection => connection.BaselineMeterDeviceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MeterDevice>(entity =>
        {
            entity.ToTable("meter_devices");
            entity.HasKey(device => device.Id);
            entity.Property(device => device.MeterKind).HasMaxLength(40).IsRequired();
            entity.Property(device => device.SerialNumber).HasMaxLength(100).IsRequired();
            entity.Property(device => device.InitialValue).HasPrecision(18, 3);
            entity.Property(device => device.FinalValue).HasPrecision(18, 3);
            entity.Property(device => device.IsAccountingBaseline).HasDefaultValue(false);
            entity.HasIndex(device => new { device.GarageId, device.MeterKind }, "IX_meter_devices_accounting_baseline")
                .IsUnique().HasFilter("\"IsAccountingBaseline\" = true AND \"IsCanceled\" = false");
            entity.Property(device => device.PreviousReadingSnapshotJson).HasColumnType("jsonb");
            entity.Property(device => device.ReplacementReason).HasMaxLength(500);
            entity.Property(device => device.CancellationReason).HasMaxLength(500);
            entity.Property(device => device.Version).IsConcurrencyToken();
            entity.HasOne<MeterDevice>().WithMany().HasForeignKey(device => device.ReplacedDeviceId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(device => new { device.GarageId, device.MeterKind, device.InstalledOn });
            entity.HasIndex(device => new { device.GarageId, device.MeterKind, device.SerialNumber }).IsUnique().HasFilter("\"IsCanceled\" = false");
            entity.HasIndex(device => new { device.GarageId, device.MeterKind })
                .IsUnique()
                .HasFilter("\"RemovedOn\" IS NULL AND \"IsCanceled\" = false");
            entity.HasOne(device => device.Garage)
                .WithMany()
                .HasForeignKey(device => device.GarageId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ChargeServiceTariffVersion>(entity =>
        {
            entity.ToTable("charge_service_tariff_versions");
            entity.HasKey(item => new { item.ChargeServiceSettingId, item.EffectiveFrom });
            entity.HasIndex(item => item.TariffId);
            entity.HasIndex(item => item.IsArchived);
            entity.HasIndex(item => new { item.ChargeServiceSettingId, item.EffectiveFrom, item.EffectiveTo })
                .HasDatabaseName("IX_charge_service_tariff_versions_active_period")
                .HasFilter("\"IsArchived\" = false");
            entity.HasOne(item => item.ChargeServiceSetting)
                .WithMany(setting => setting.TariffVersions)
                .HasForeignKey(item => item.ChargeServiceSettingId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(item => item.Tariff)
                .WithMany()
                .HasForeignKey(item => item.TariffId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<GarageTariffAssignment>(entity =>
        {
            entity.ToTable("garage_tariff_assignments", table => table.HasCheckConstraint(
                "CK_garage_tariff_assignments_period", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\""));
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Comment).HasMaxLength(2000);
            entity.Property(item => item.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.HasIndex(item => new { item.GarageId, item.ChargeServiceSettingId, item.EffectiveFrom })
                .IsUnique().HasFilter("\"IsArchived\" = false");
            entity.HasIndex(item => new { item.ChargeServiceSettingId, item.EffectiveFrom, item.EffectiveTo })
                .HasFilter("\"IsArchived\" = false");
            entity.HasIndex(item => item.TariffId);
            entity.HasOne(item => item.Garage).WithMany().HasForeignKey(item => item.GarageId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.ChargeServiceSetting).WithMany().HasForeignKey(item => item.ChargeServiceSettingId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.Tariff).WithMany().HasForeignKey(item => item.TariffId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MeterReading>(entity =>
        {
            entity.ToTable("meter_readings");
            entity.HasKey(reading => reading.Id);
            entity.Property(reading => reading.MeterKind).HasMaxLength(40).IsRequired();
            entity.Property(reading => reading.CurrentValue).HasPrecision(18, 3);
            entity.Property(reading => reading.PreviousValue).HasPrecision(18, 3);
            entity.Property(reading => reading.PreviousDeviceConsumption).HasPrecision(18, 3).HasDefaultValue(0m);
            entity.Property(reading => reading.Consumption).HasPrecision(18, 3);
            entity.Property(reading => reading.IsMeterReplacement).HasDefaultValue(false);
            entity.Property(reading => reading.HasGapWarning).HasDefaultValue(false);
            entity.Property(reading => reading.Comment).HasColumnType("text");
            entity.Property(reading => reading.Version).IsConcurrencyToken();
            entity.HasIndex(reading => reading.AccountingMonth);
            entity.HasIndex(reading => reading.ReadingDate);
            entity.HasIndex(reading => reading.GarageId);
            entity.HasIndex(reading => reading.MeterDeviceId);
            entity.HasIndex(reading => new { reading.MeterKind, reading.AccountingMonth, reading.GarageId })
                .HasFilter("\"IsCanceled\" = false");
            entity.HasIndex(reading => new { reading.GarageId, reading.MeterKind, reading.AccountingMonth })
                .IsUnique()
                .HasFilter("\"IsCanceled\" = false");
            entity.HasOne(reading => reading.Garage)
                .WithMany()
                .HasForeignKey(reading => reading.GarageId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(reading => reading.MeterDevice)
                .WithMany()
                .HasForeignKey(reading => reading.MeterDeviceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Fund>(entity =>
        {
            entity.ToTable("funds");
            entity.HasKey(fund => fund.Id);
            entity.Property(fund => fund.Name).HasMaxLength(200).IsRequired();
            entity.Property(fund => fund.NormalizedName).HasMaxLength(200).IsRequired();
            entity.Property(fund => fund.Balance).HasPrecision(18, 2);
            entity.Property(fund => fund.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.HasIndex(fund => fund.NormalizedName)
                .IsUnique()
                .HasFilter("\"IsArchived\" = false");
            entity.HasIndex(fund => fund.SortOrder);
        });

        modelBuilder.Entity<FundOperation>(entity =>
        {
            entity.ToTable("fund_operations");
            entity.HasKey(operation => operation.Id);
            entity.Property(operation => operation.OperationKind).HasMaxLength(20).IsRequired();
            entity.Property(operation => operation.Amount).HasPrecision(18, 2);
            entity.Property(operation => operation.BalanceBefore).HasPrecision(18, 2);
            entity.Property(operation => operation.BalanceAfter).HasPrecision(18, 2);
            entity.Property(operation => operation.Reason).HasColumnType("text").IsRequired();
            entity.Property(operation => operation.IsCanceled).HasDefaultValue(false);
            entity.HasIndex(operation => operation.FundId);
            entity.HasIndex(operation => operation.SourceFinancialOperationId)
                .IsUnique()
                .HasFilter("\"SourceFinancialOperationId\" IS NOT NULL");
            entity.HasIndex(operation => operation.CreatedAtUtc);
            entity.HasIndex(operation => new { operation.FundId, operation.CreatedAtUtc, operation.Id });
            entity.HasIndex(operation => operation.OperationKind);
            entity.HasIndex(operation => operation.IsCanceled);
            entity.HasOne(operation => operation.Fund)
                .WithMany(fund => fund.Operations)
                .HasForeignKey(operation => operation.FundId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(operation => operation.SourceFinancialOperation)
                .WithMany()
                .HasForeignKey(operation => operation.SourceFinancialOperationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StaffSalaryAdjustment>(entity =>
        {
            entity.ToTable(
                "staff_salary_adjustments",
                table =>
                {
                    table.HasCheckConstraint(
                        "CK_staff_salary_adjustments_AdjustmentType",
                        "\"AdjustmentType\" IN ('bonus', 'penalty')");
                    table.HasCheckConstraint(
                        "CK_staff_salary_adjustments_Amount",
                        "\"Amount\" > 0");
                });
            entity.HasKey(adjustment => adjustment.Id);
            entity.Property(adjustment => adjustment.AdjustmentType).HasMaxLength(20).IsRequired();
            entity.Property(adjustment => adjustment.Amount).HasPrecision(18, 2);
            entity.Property(adjustment => adjustment.DocumentNumber).HasMaxLength(120);
            entity.Property(adjustment => adjustment.Reason).HasMaxLength(1000).IsRequired();
            entity.Property(adjustment => adjustment.CancellationReason).HasMaxLength(1000);
            entity.Property(adjustment => adjustment.IsCanceled).HasDefaultValue(false);
            entity.Property(adjustment => adjustment.Version).IsConcurrencyToken();
            entity.HasIndex(adjustment => adjustment.AccountingMonth);
            entity.HasIndex(adjustment => adjustment.StaffMemberId);
            entity.HasIndex(adjustment => new
            {
                adjustment.StaffMemberId,
                adjustment.AccountingMonth,
                adjustment.AdjustmentType
            });
            entity.HasOne(adjustment => adjustment.StaffMember)
                .WithMany()
                .HasForeignKey(adjustment => adjustment.StaffMemberId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CashBankTransfer>(entity =>
        {
            entity.ToTable(
                "cash_bank_transfers",
                table => table.HasCheckConstraint(
                    "CK_cash_bank_transfers_Amount",
                    "\"Amount\" > 0"));
            entity.HasKey(transfer => transfer.Id);
            entity.Property(transfer => transfer.Amount).HasPrecision(18, 2);
            entity.Property(transfer => transfer.Comment).HasMaxLength(1000);
            entity.Property(transfer => transfer.IsCanceled).HasDefaultValue(false);
            entity.HasIndex(transfer => transfer.TransferDate);
            entity.HasIndex(transfer => transfer.CreatedAtUtc);
            entity.HasIndex(transfer => transfer.ActorUserId);
            entity.HasIndex(transfer => transfer.IsCanceled);
        });

        modelBuilder.Entity<CashBankBalanceOperation>(entity =>
        {
            entity.ToTable(
                "cash_bank_balance_operations",
                table =>
                {
                    table.HasCheckConstraint(
                        "CK_cash_bank_balance_operations_Account",
                        "\"Account\" IN ('cash', 'bank')");
                    table.HasCheckConstraint(
                        "CK_cash_bank_balance_operations_OperationKind",
                        "\"OperationKind\" IN ('opening_balance', 'adjustment')");
                    table.HasCheckConstraint(
                        "CK_cash_bank_balance_operations_Direction",
                        "\"Direction\" IN ('increase', 'decrease')");
                    table.HasCheckConstraint(
                        "CK_cash_bank_balance_operations_Amount",
                        "\"Amount\" > 0");
                });
            entity.HasKey(operation => operation.Id);
            entity.Property(operation => operation.Account).HasMaxLength(20).IsRequired();
            entity.Property(operation => operation.OperationKind).HasMaxLength(30).IsRequired();
            entity.Property(operation => operation.Direction).HasMaxLength(20).IsRequired();
            entity.Property(operation => operation.Amount).HasPrecision(18, 2);
            entity.Property(operation => operation.Reason).HasMaxLength(1000).IsRequired();
            entity.HasIndex(operation => operation.OperationDate);
            entity.HasIndex(operation => operation.CreatedAtUtc);
            entity.HasIndex(operation => operation.ActorUserId);
            entity.HasIndex(operation => new { operation.Account, operation.OperationKind });
        });

        modelBuilder.Entity<GarageReportQuickList>(entity =>
        {
            entity.ToTable("garage_report_quick_lists");
            entity.HasKey(quickList => quickList.Id);
            entity.Property(quickList => quickList.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            entity.Property(quickList => quickList.Name).HasMaxLength(100).IsRequired();
            entity.Property(quickList => quickList.NormalizedName).HasMaxLength(100).IsRequired();
            entity.HasIndex(quickList => quickList.NormalizedName)
                .IsUnique()
                .HasFilter("\"IsArchived\" = false");
            entity.HasIndex(quickList => quickList.UpdatedAtUtc);
        });

        modelBuilder.Entity<GarageReportQuickListGarage>(entity =>
        {
            entity.ToTable("garage_report_quick_list_garages");
            entity.HasKey(item => new { item.QuickListId, item.GarageId });
            entity.HasOne(item => item.QuickList)
                .WithMany(quickList => quickList.Garages)
                .HasForeignKey(item => item.QuickListId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(item => item.Garage)
                .WithMany()
                .HasForeignKey(item => item.GarageId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(item => item.GarageId);
        });

        modelBuilder.Entity<AccessImportRun>(entity =>
        {
            entity.ToTable("access_import_runs");
            entity.HasKey(run => run.Id);
            entity.Property(run => run.Mode).HasMaxLength(40).IsRequired();
            entity.Property(run => run.Status).HasMaxLength(40).IsRequired();
            entity.Property(run => run.OriginalFileName).HasMaxLength(260).IsRequired();
            entity.Property(run => run.FileExtension).HasMaxLength(20).IsRequired();
            entity.Property(run => run.ContentSha256).HasMaxLength(64).IsRequired();
            entity.Property(run => run.Summary).HasMaxLength(1000).IsRequired();
            entity.Property(run => run.ReportJson).HasColumnType("jsonb").IsRequired();
            entity.HasIndex(run => run.StartedAtUtc);
            entity.HasIndex(run => run.Status);
            entity.HasIndex(run => run.ContentSha256);
            entity.HasIndex(run => new { run.Status, run.StartedAtUtc });
            entity.HasIndex(run => new { run.ContentSha256, run.StartedAtUtc });
        });

        modelBuilder.Entity<AccessImportRunLogEntry>(entity =>
        {
            entity.ToTable("access_import_run_log_entries");
            entity.HasKey(entry => entry.Id);
            entity.Property(entry => entry.Level).HasMaxLength(20).IsRequired();
            entity.Property(entry => entry.StepCode).HasMaxLength(120).IsRequired();
            entity.Property(entry => entry.Message).HasMaxLength(1000).IsRequired();
            entity.Property(entry => entry.DetailsJson).HasColumnType("jsonb").IsRequired();
            entity.HasIndex(entry => entry.AccessImportRunId);
            entity.HasIndex(entry => entry.CreatedAtUtc);
            entity.HasIndex(entry => new { entry.AccessImportRunId, entry.CreatedAtUtc });
        });

        modelBuilder.Entity<AccessImportRowFingerprint>(entity =>
        {
            entity.ToTable("access_import_row_fingerprints");
            entity.HasKey(fingerprint => fingerprint.Id);
            entity.Property(fingerprint => fingerprint.FingerprintKey).HasMaxLength(520).IsRequired();
            entity.Property(fingerprint => fingerprint.SourceSystem).HasMaxLength(80).IsRequired();
            entity.Property(fingerprint => fingerprint.EntityType).HasMaxLength(120).IsRequired();
            entity.Property(fingerprint => fingerprint.ExternalId).HasMaxLength(240);
            entity.Property(fingerprint => fingerprint.RowHash).HasMaxLength(64).IsRequired();
            entity.Property(fingerprint => fingerprint.TargetEntityType).HasMaxLength(120);
            entity.Property(fingerprint => fingerprint.TargetEntityId).HasMaxLength(120);
            entity.HasIndex(fingerprint => fingerprint.FingerprintKey).IsUnique();
            entity.HasIndex(fingerprint => new { fingerprint.SourceSystem, fingerprint.EntityType });
            entity.HasIndex(fingerprint => fingerprint.AccessImportRunId);
        });

        modelBuilder.Entity<AccessImportQuarantineItem>(entity =>
        {
            entity.ToTable("access_import_quarantine_items");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.SourceSystem).HasMaxLength(80).IsRequired();
            entity.Property(item => item.EntityType).HasMaxLength(120).IsRequired();
            entity.Property(item => item.ExternalId).HasMaxLength(240);
            entity.Property(item => item.RowHash).HasMaxLength(64).IsRequired();
            entity.Property(item => item.ReasonCode).HasMaxLength(120).IsRequired();
            entity.Property(item => item.ReasonMessage).HasMaxLength(1000).IsRequired();
            entity.Property(item => item.Severity).HasMaxLength(20).IsRequired();
            entity.Property(item => item.RowSnapshotJson).HasColumnType("jsonb").IsRequired();
            entity.Property(item => item.Status).HasMaxLength(20).IsRequired();
            entity.Property(item => item.ResolutionComment).HasMaxLength(1000);
            entity.HasIndex(item => item.AccessImportRunId);
            entity.HasIndex(item => item.Status);
            entity.HasIndex(item => item.CreatedAtUtc);
            entity.HasIndex(item => new { item.Status, item.CreatedAtUtc, item.Id });
            entity.HasIndex(item => new { item.Status, item.AccessImportRunId, item.CreatedAtUtc, item.Id });
            entity.HasIndex(item => new { item.SourceSystem, item.EntityType });
            entity.HasIndex(item => item.RowHash);
        });

        modelBuilder.Entity<AccessImportCreatedRecord>(entity =>
        {
            entity.ToTable("access_import_created_records");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.SourceSystem).HasMaxLength(80).IsRequired();
            entity.Property(record => record.SourceEntityType).HasMaxLength(120).IsRequired();
            entity.Property(record => record.SourceExternalId).HasMaxLength(240);
            entity.Property(record => record.SourceRowHash).HasMaxLength(64).IsRequired();
            entity.Property(record => record.TargetEntityType).HasMaxLength(120).IsRequired();
            entity.Property(record => record.TargetEntityId).HasMaxLength(120).IsRequired();
            entity.Property(record => record.TargetDisplayName).HasMaxLength(300);
            entity.Property(record => record.RollbackStatus).HasMaxLength(40).IsRequired();
            entity.Property(record => record.RollbackReason).HasMaxLength(1000);
            entity.HasIndex(record => record.AccessImportRunId);
            entity.HasIndex(record => record.CreatedAtUtc);
            entity.HasIndex(record => record.RollbackStatus);
            entity.HasIndex(record => new { record.AccessImportRunId, record.TargetEntityType, record.TargetEntityId }).IsUnique();
            entity.HasIndex(record => new { record.SourceSystem, record.SourceEntityType });
            entity.HasIndex(record => record.SourceRowHash);
        });

        modelBuilder.Entity<IntegrationSecretSetting>(entity =>
        {
            entity.ToTable("integration_secret_settings");
            entity.HasKey(setting => setting.Id);
            entity.Property(setting => setting.Provider).HasMaxLength(100).IsRequired();
            entity.Property(setting => setting.SettingKey).HasMaxLength(120).IsRequired();
            entity.Property(setting => setting.NormalizedProvider).HasMaxLength(100).IsRequired();
            entity.Property(setting => setting.NormalizedSettingKey).HasMaxLength(120).IsRequired();
            entity.Property(setting => setting.Purpose).HasMaxLength(240).IsRequired();
            entity.Property(setting => setting.ProtectedValue).HasColumnType("text").IsRequired();
            entity.HasIndex(setting => new { setting.NormalizedProvider, setting.NormalizedSettingKey })
                .IsUnique()
                .HasDatabaseName("IX_integration_secret_settings_provider_key");
            entity.HasIndex(setting => setting.Provider);
            entity.HasIndex(setting => setting.UpdatedAtUtc);
        });
    }

    private void RotateOptimisticConcurrencyVersions()
    {
        foreach (var entry in ChangeTracker.Entries<IOptimisticConcurrencyEntity>())
        {
            if (entry.State == EntityState.Added && entry.Entity.Version == Guid.Empty)
            {
                entry.Entity.Version = Guid.NewGuid();
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.Version = Guid.NewGuid();
            }
        }
    }

    private void NormalizeAuditEventRelatedFields()
    {
        foreach (var entry in ChangeTracker.Entries<AuditEvent>())
        {
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }

            var auditEvent = entry.Entity;
            var metadata = ParseAuditMetadata(auditEvent.MetadataJson);

            auditEvent.Section ??= GetAuditSection(auditEvent.Action);
            auditEvent.ActionKind ??= GetAuditActionKind(auditEvent.Action);
            auditEvent.EntityDisplayName ??= ExtractAuditMetadataValue(metadata, 256, "entityDisplayName", "displayName", "name", "title");
            auditEvent.RelatedGarageId ??= ExtractAuditMetadataValue(metadata, 120, "relatedGarageId", "garageId");
            auditEvent.RelatedGarageNumber ??= ExtractAuditMetadataValue(metadata, 80, "relatedGarageNumber", "garageNumber");
            auditEvent.RelatedAccountingMonth ??= ExtractAuditMetadataValue(metadata, 32, "relatedAccountingMonth", "accountingMonth", "period", "month");
            auditEvent.RelatedCounterpartyId ??= ExtractAuditMetadataValue(metadata, 120, "relatedCounterpartyId", "counterpartyId", "supplierId", "ownerId", "employeeId");
            auditEvent.RelatedCounterpartyName ??= ExtractAuditMetadataValue(metadata, 256, "relatedCounterpartyName", "counterpartyName", "supplierName", "ownerName", "employeeName");
            auditEvent.RelatedDocumentId ??= ExtractAuditMetadataValue(metadata, 120, "relatedDocumentId", "documentId", "operationId", "paymentId", "accrualId", "invoiceId", "receiptId");
            auditEvent.RelatedDocumentNumber ??= ExtractAuditMetadataValue(metadata, 120, "relatedDocumentNumber", "documentNumber", "operationNumber", "paymentNumber", "invoiceNumber", "receiptNumber");
        }
    }

    private static IReadOnlyDictionary<string, string> ParseAuditMetadata(string? metadataJson)
    {
        if (string.IsNullOrWhiteSpace(metadataJson))
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            using var document = JsonDocument.Parse(metadataJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (IsSensitiveAuditMetadataKey(property.Name))
                {
                    continue;
                }

                var value = property.Value.ValueKind switch
                {
                    JsonValueKind.String => property.Value.GetString(),
                    JsonValueKind.Number => property.Value.GetRawText(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    _ => null
                };

                if (!string.IsNullOrWhiteSpace(value))
                {
                    metadata[property.Name] = value.Trim();
                }
            }

            return metadata;
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static string? ExtractAuditMetadataValue(IReadOnlyDictionary<string, string> metadata, int maxLength, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (!metadata.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            return value.Length <= maxLength ? value : value[..maxLength];
        }

        return null;
    }

    private static bool IsSensitiveAuditMetadataKey(string key)
    {
        return key.Contains("password", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("token", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("secret", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("key", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("email", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("phone", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("passport", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("card", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("bankAccount", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("accountNumber", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("address", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetAuditSection(string action)
    {
        var separatorIndex = action.IndexOf('.', StringComparison.Ordinal);
        var section = separatorIndex > 0 ? action[..separatorIndex] : "system";
        return section.Length <= 80 ? section : section[..80];
    }

    private static string GetAuditActionKind(string action)
    {
        var normalized = action.ToLowerInvariant();

        if (normalized.Contains("_created", StringComparison.Ordinal))
        {
            return "create";
        }

        if (normalized.Contains("_updated", StringComparison.Ordinal) || normalized.Contains("password_changed", StringComparison.Ordinal))
        {
            return "update";
        }

        if (normalized.Contains("_archived", StringComparison.Ordinal))
        {
            return "archive";
        }

        if (normalized.Contains("_restored", StringComparison.Ordinal))
        {
            return "restore";
        }

        if (normalized.Contains("_canceled", StringComparison.Ordinal) || normalized.Contains("_cancelled", StringComparison.Ordinal))
        {
            return "cancel";
        }

        if (normalized.Contains("_deleted", StringComparison.Ordinal))
        {
            return "delete";
        }

        if (normalized.Contains("_failed", StringComparison.Ordinal) || normalized.Contains("_rate_limited", StringComparison.Ordinal) || normalized.Contains("_inactive", StringComparison.Ordinal))
        {
            return "fail";
        }

        if (normalized.Contains("_generated", StringComparison.Ordinal))
        {
            return "generate";
        }

        if (normalized.StartsWith("auth.login", StringComparison.Ordinal))
        {
            return "login";
        }

        if (normalized.StartsWith("import.", StringComparison.Ordinal))
        {
            return "import";
        }

        if (normalized.Contains("_exported", StringComparison.Ordinal) || normalized.Contains(".export", StringComparison.Ordinal))
        {
            return "export";
        }

        return "other";
    }
}
