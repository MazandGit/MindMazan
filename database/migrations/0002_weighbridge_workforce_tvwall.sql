-- MindMazan migration proposal 0002
-- Target: SQLite 3.x bundled with System.Data.SQLite; Windows 8.1 x64.
-- This script is NOT yet wired to Database.Initialize. Apply only after backup,
-- migration runner integration, schema-diff review and upgrade/rollback tests.
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS SchemaMigrations (
    Version INTEGER PRIMARY KEY,
    Name TEXT NOT NULL,
    AppliedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS Vehicles (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    PlateNumber TEXT NOT NULL COLLATE NOCASE UNIQUE,
    DisplayName TEXT,
    VehicleType TEXT,
    IsActive INTEGER NOT NULL DEFAULT 1 CHECK(IsActive IN (0,1)),
    Notes TEXT
);

CREATE TABLE IF NOT EXISTS WeighbridgeReadings (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Mode TEXT NOT NULL CHECK(Mode IN ('DIRECT','INDIRECT')),
    ReadingKind TEXT NOT NULL CHECK(ReadingKind IN ('LOADED','EMPTY','SINGLE')),
    Source TEXT NOT NULL CHECK(Source IN ('HARDWARE','MANUAL','IMPORTED')),
    WeightKg TEXT NOT NULL,
    IsStable INTEGER NOT NULL DEFAULT 0 CHECK(IsStable IN (0,1)),
    DeviceCode TEXT,
    RawPayload TEXT,
    PlateNumber TEXT,
    PartyId INTEGER,
    DriverPartyId INTEGER,
    CapturedAt TEXT NOT NULL,
    CapturedBy INTEGER NOT NULL,
    SourceRecordKey TEXT,
    PayloadHash TEXT,
    FOREIGN KEY(PartyId) REFERENCES Parties(Id),
    FOREIGN KEY(DriverPartyId) REFERENCES Parties(Id),
    FOREIGN KEY(CapturedBy) REFERENCES AppUsers(Id)
);
CREATE INDEX IF NOT EXISTS IX_WeighbridgeReadings_Plate_Time
    ON WeighbridgeReadings(PlateNumber, CapturedAt);
CREATE INDEX IF NOT EXISTS IX_WeighbridgeReadings_Party_Time
    ON WeighbridgeReadings(PartyId, CapturedAt);

CREATE TABLE IF NOT EXISTS WeighbridgeOperations (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Mode TEXT NOT NULL CHECK(Mode IN ('DIRECT','INDIRECT')),
    Direction TEXT NOT NULL CHECK(Direction IN ('IN','OUT')),
    PartyId INTEGER NOT NULL,
    GrossReadingId INTEGER,
    EmptyReadingId INTEGER,
    SingleReadingId INTEGER,
    NetWeightKg TEXT NOT NULL,
    BasketCount INTEGER NOT NULL DEFAULT 0 CHECK(BasketCount >= 0),
    Description TEXT,
    PlateNumber TEXT,
    VehicleId INTEGER,
    DriverPartyId INTEGER,
    AdditionalFieldsJson TEXT,
    SourceDocumentId INTEGER,
    Status TEXT NOT NULL DEFAULT 'REVIEW',
    CreatedAt TEXT NOT NULL,
    CreatedBy INTEGER NOT NULL,
    UpdatedAt TEXT,
    UpdatedBy INTEGER,
    FOREIGN KEY(PartyId) REFERENCES Parties(Id),
    FOREIGN KEY(GrossReadingId) REFERENCES WeighbridgeReadings(Id),
    FOREIGN KEY(EmptyReadingId) REFERENCES WeighbridgeReadings(Id),
    FOREIGN KEY(SingleReadingId) REFERENCES WeighbridgeReadings(Id),
    FOREIGN KEY(VehicleId) REFERENCES Vehicles(Id),
    FOREIGN KEY(DriverPartyId) REFERENCES Parties(Id),
    FOREIGN KEY(SourceDocumentId) REFERENCES Documents(Id),
    FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id),
    FOREIGN KEY(UpdatedBy) REFERENCES AppUsers(Id),
    CHECK (
      (Mode='DIRECT' AND PlateNumber IS NOT NULL AND
       ((GrossReadingId IS NOT NULL AND EmptyReadingId IS NOT NULL AND SingleReadingId IS NULL) OR
        (GrossReadingId IS NULL AND EmptyReadingId IS NULL AND SingleReadingId IS NOT NULL)))
      OR
      (Mode='INDIRECT' AND PlateNumber IS NULL AND VehicleId IS NULL AND DriverPartyId IS NULL
       AND GrossReadingId IS NULL AND EmptyReadingId IS NULL AND SingleReadingId IS NOT NULL)
    )
);
CREATE INDEX IF NOT EXISTS IX_WeighbridgeOperations_Party_Status
    ON WeighbridgeOperations(PartyId, Status);
CREATE INDEX IF NOT EXISTS IX_WeighbridgeOperations_Direction
    ON WeighbridgeOperations(Direction, CreatedAt);

CREATE TABLE IF NOT EXISTS WorkGroups (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Code TEXT NOT NULL UNIQUE,
    Title TEXT NOT NULL,
    WorkGroupType TEXT NOT NULL,
    ContractCode TEXT,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT
);

CREATE TABLE IF NOT EXISTS EmployeeProfiles (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    PartyId INTEGER NOT NULL UNIQUE,
    Gender TEXT CHECK(Gender IN ('MALE','FEMALE','UNSPECIFIED')),
    EmploymentType TEXT,
    JobTitle TEXT,
    DefaultWorkGroupId INTEGER,
    IsActive INTEGER NOT NULL DEFAULT 1,
    FOREIGN KEY(PartyId) REFERENCES Parties(Id),
    FOREIGN KEY(DefaultWorkGroupId) REFERENCES WorkGroups(Id)
);

CREATE TABLE IF NOT EXISTS WorkGroupRoster (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    WorkGroupId INTEGER NOT NULL,
    EmployeeProfileId INTEGER NOT NULL,
    ValidFrom TEXT NOT NULL,
    ValidTo TEXT,
    FOREIGN KEY(WorkGroupId) REFERENCES WorkGroups(Id),
    FOREIGN KEY(EmployeeProfileId) REFERENCES EmployeeProfiles(Id),
    UNIQUE(WorkGroupId, EmployeeProfileId, ValidFrom)
);

CREATE TABLE IF NOT EXISTS WorkforceDailySheets (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    WorkDate TEXT NOT NULL UNIQUE,
    Status TEXT NOT NULL DEFAULT 'OPEN' CHECK(Status IN ('OPEN','EDITING','REVIEW','LOCKED')),
    Version INTEGER NOT NULL DEFAULT 1,
    LockedAt TEXT,
    LockedBy INTEGER,
    UnlockReason TEXT,
    UpdatedAt TEXT NOT NULL,
    UpdatedBy INTEGER NOT NULL,
    FOREIGN KEY(LockedBy) REFERENCES AppUsers(Id),
    FOREIGN KEY(UpdatedBy) REFERENCES AppUsers(Id)
);

CREATE TABLE IF NOT EXISTS DailyAttendance (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    DailySheetId INTEGER NOT NULL,
    EmployeeProfileId INTEGER,
    AggregateGroupCode TEXT,
    Gender TEXT CHECK(Gender IN ('MALE','FEMALE','UNSPECIFIED')),
    Headcount INTEGER NOT NULL DEFAULT 1 CHECK(Headcount > 0),
    StartAt TEXT,
    EndAt TEXT,
    DurationMinutes INTEGER NOT NULL DEFAULT 0 CHECK(DurationMinutes >= 0),
    OvertimeMinutes INTEGER NOT NULL DEFAULT 0 CHECK(OvertimeMinutes >= 0 AND OvertimeMinutes <= DurationMinutes),
    AttendanceType TEXT NOT NULL DEFAULT 'INDIVIDUAL' CHECK(AttendanceType IN ('INDIVIDUAL','AGGREGATE','OTHER')),
    Notes TEXT,
    CreatedAt TEXT NOT NULL,
    CreatedBy INTEGER NOT NULL,
    FOREIGN KEY(DailySheetId) REFERENCES WorkforceDailySheets(Id),
    FOREIGN KEY(EmployeeProfileId) REFERENCES EmployeeProfiles(Id),
    FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id),
    CHECK((AttendanceType='INDIVIDUAL' AND EmployeeProfileId IS NOT NULL AND Headcount=1)
       OR (AttendanceType IN ('AGGREGATE','OTHER') AND EmployeeProfileId IS NULL))
);
CREATE INDEX IF NOT EXISTS IX_DailyAttendance_Sheet
    ON DailyAttendance(DailySheetId, AttendanceType);

CREATE TABLE IF NOT EXISTS DailyWorkAllocations (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    DailySheetId INTEGER NOT NULL,
    WeighbridgeOperationId INTEGER,
    WorkGroupId INTEGER NOT NULL,
    WorkStageCode TEXT NOT NULL,
    AllocatedKg TEXT NOT NULL DEFAULT '0',
    AllocatedUnits TEXT NOT NULL DEFAULT '0',
    DurationMinutes INTEGER NOT NULL DEFAULT 0 CHECK(DurationMinutes >= 0),
    OvertimeMinutes INTEGER NOT NULL DEFAULT 0 CHECK(OvertimeMinutes >= 0 AND OvertimeMinutes <= DurationMinutes),
    MaleCount INTEGER NOT NULL DEFAULT 0 CHECK(MaleCount >= 0),
    FemaleCount INTEGER NOT NULL DEFAULT 0 CHECK(FemaleCount >= 0),
    DriverPartyId INTEGER,
    VehicleId INTEGER,
    Notes TEXT,
    CreatedAt TEXT NOT NULL,
    CreatedBy INTEGER NOT NULL,
    FOREIGN KEY(DailySheetId) REFERENCES WorkforceDailySheets(Id),
    FOREIGN KEY(WeighbridgeOperationId) REFERENCES WeighbridgeOperations(Id),
    FOREIGN KEY(WorkGroupId) REFERENCES WorkGroups(Id),
    FOREIGN KEY(DriverPartyId) REFERENCES Parties(Id),
    FOREIGN KEY(VehicleId) REFERENCES Vehicles(Id),
    FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id)
);
CREATE INDEX IF NOT EXISTS IX_DailyWorkAllocations_SourceStage
    ON DailyWorkAllocations(WeighbridgeOperationId, WorkStageCode);
CREATE INDEX IF NOT EXISTS IX_DailyWorkAllocations_Group
    ON DailyWorkAllocations(DailySheetId, WorkGroupId);

CREATE TABLE IF NOT EXISTS DailyWorkAllocationWorkers (
    AllocationId INTEGER NOT NULL,
    AttendanceId INTEGER NOT NULL,
    PRIMARY KEY(AllocationId, AttendanceId),
    FOREIGN KEY(AllocationId) REFERENCES DailyWorkAllocations(Id),
    FOREIGN KEY(AttendanceId) REFERENCES DailyAttendance(Id)
);

CREATE TABLE IF NOT EXISTS DailyOverheadPools (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    DailySheetId INTEGER NOT NULL,
    ExpenseCode TEXT NOT NULL,
    AmountRial INTEGER NOT NULL CHECK(AmountRial >= 0),
    AllocationDriver TEXT NOT NULL CHECK(AllocationDriver IN ('TONNAGE','WORK_HOURS','PERSON_HOURS','DIRECT_COST','EQUAL_SHARE')),
    Notes TEXT,
    FOREIGN KEY(DailySheetId) REFERENCES WorkforceDailySheets(Id)
);

CREATE TABLE IF NOT EXISTS DailyOverheadDistributions (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    OverheadPoolId INTEGER NOT NULL,
    WorkGroupId INTEGER NOT NULL,
    DriverValue TEXT NOT NULL,
    AmountRial INTEGER NOT NULL CHECK(AmountRial >= 0),
    FOREIGN KEY(OverheadPoolId) REFERENCES DailyOverheadPools(Id),
    FOREIGN KEY(WorkGroupId) REFERENCES WorkGroups(Id),
    UNIQUE(OverheadPoolId, WorkGroupId)
);

CREATE TABLE IF NOT EXISTS TvWallProfiles (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ProfileCode TEXT NOT NULL UNIQUE,
    Title TEXT NOT NULL,
    IdentityTheme TEXT NOT NULL DEFAULT 'executive',
    PrivacyMode TEXT NOT NULL DEFAULT 'profiles',
    RotationSeconds INTEGER NOT NULL DEFAULT 10 CHECK(RotationSeconds BETWEEN 3 AND 3600),
    IsActive INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS TvWallPages (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ProfileId INTEGER NOT NULL,
    PageKey TEXT NOT NULL,
    SortOrder INTEGER NOT NULL,
    DurationSeconds INTEGER,
    IsEnabled INTEGER NOT NULL DEFAULT 1,
    FilterJson TEXT,
    LayoutJson TEXT,
    FOREIGN KEY(ProfileId) REFERENCES TvWallProfiles(Id),
    UNIQUE(ProfileId, PageKey)
);

CREATE TABLE IF NOT EXISTS ExternalProviders (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ProviderKey TEXT NOT NULL UNIQUE,
    Title TEXT NOT NULL,
    BaseUrl TEXT,
    ConfigurationJson TEXT,
    CredentialRef TEXT,
    CacheSeconds INTEGER NOT NULL DEFAULT 300,
    MinimumIntervalSeconds INTEGER NOT NULL DEFAULT 5,
    Attribution TEXT,
    IsEnabled INTEGER NOT NULL DEFAULT 0,
    LastStatus TEXT,
    LastFetchedAt TEXT
);

CREATE TABLE IF NOT EXISTS ExternalSnapshots (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ProviderId INTEGER NOT NULL,
    RequestKey TEXT NOT NULL,
    FetchedAtUtc TEXT NOT NULL,
    SourceTime TEXT,
    Unit TEXT,
    PayloadJson TEXT NOT NULL,
    PayloadHash TEXT NOT NULL,
    IsStale INTEGER NOT NULL DEFAULT 0,
    Status TEXT NOT NULL,
    FOREIGN KEY(ProviderId) REFERENCES ExternalProviders(Id),
    UNIQUE(ProviderId, RequestKey, PayloadHash)
);

-- Seed only configurable TV defaults; no operational transactions or private data.
INSERT OR IGNORE INTO TvWallProfiles(ProfileCode, Title, IdentityTheme, PrivacyMode, RotationSeconds)
VALUES('EXECUTIVE_DEFAULT', 'نمایشگر مدیریتی', 'executive', 'profiles', 10);

-- The page records are inserted by the migration runner after resolving ProfileId,
-- so this SQL remains safe for databases where a profile already exists.
