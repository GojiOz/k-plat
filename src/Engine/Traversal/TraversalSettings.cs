namespace KPlat.Engine;

public sealed record TraversalSettings {
  public string Sources { get; private init; } = "engine";
  public int AirJumps { get; private init; } = 0;
  public float AirJumpSpeed { get; private init; } = 680f;
  public bool AirJumpVariable { get; private init; } = false;
  public bool RefillOnBounce { get; private init; } = false;
  public bool RefillInRegion { get; private init; } = false;
  public bool RefillOnWall { get; private init; } = false;
  public bool GroundDash { get; private init; } = false;
  public int AirDashes { get; private init; } = 0;
  public bool EightWayDash { get; private init; } = false;
  public bool DashSteer { get; private init; } = false;
  public float DashSpeed { get; private init; } = 1300f;
  public float DashGravity { get; private init; } = 0f;
  public int DashTicks { get; private init; } = 12;
  public int DashCooldown { get; private init; } = 24;
  public float CrouchHeight { get; private init; } = 0f;
  public float CrouchHurtHeight { get; private init; } = 0f;
  public float CrawlSpeed { get; private init; } = 140f;
  public bool Slide { get; private init; } = false;
  public int SlideTicks { get; private init; } = 24;
  public float SlideDecay { get; private init; } = 2200f;
  public bool WallSlide { get; private init; } = false;
  public bool WallJump { get; private init; } = false;
  public bool WallHold { get; private init; } = true;
  public float WallFall { get; private init; } = 130f;
  public float WallJumpX { get; private init; } = 440f;
  public float WallJumpY { get; private init; } = 680f;
  public int WallLock { get; private init; } = 10;
  public int WallCooldown { get; private init; } = 14;
  public bool Ledge { get; private init; } = false;
  public bool AutoLedge { get; private init; } = false;
  public float LedgeReach { get; private init; } = 18f;
  public float LedgeHeight { get; private init; } = 64f;
  public int MantleTicks { get; private init; } = 18;
  public bool Climb { get; private init; } = false;
  public float ClimbSpeed { get; private init; } = 260f;
  public bool ClimbAttack { get; private init; } = false;
  public bool ClimbCarry { get; private init; } = false;
  public bool Swim { get; private init; } = false;
  public bool SwimAttack { get; private init; } = false;
  public bool SwimCarry { get; private init; } = false;
  public float WaterGravity { get; private init; } = 0.28f;
  public float SwimSpeedX { get; private init; } = 320f;
  public float SwimSpeedY { get; private init; } = 280f;
  public float SwimAcceleration { get; private init; } = 2100f;
  public float WaterDrag { get; private init; } = 4f;
  public float BreachSpeed { get; private init; } = 610f;
  public bool Charge { get; private init; } = false;
  public int ChargeTicks { get; private init; } = 45;
  public float ChargeMin { get; private init; } = 500f;
  public float ChargeMax { get; private init; } = 1000f;
  public bool Slam { get; private init; } = false;
  public float SlamSpeed { get; private init; } = 1500f;
  public int SlamRecovery { get; private init; } = 12;
  public float SlamDamage { get; private init; } = 0f;
  public bool Glide { get; private init; } = false;
  public float GlideGravity { get; private init; } = 0.20f;
  public float GlideFall { get; private init; } = 170f;
  public float GlideControl { get; private init; } = 1f;
  public bool Hover { get; private init; } = false;
  public int HoverTicks { get; private init; } = 75;
  public bool Flight { get; private init; } = false;
  public bool UnlimitedFlight { get; private init; } = false;
  public int FlightTicks { get; private init; } = 120;
  public int FlightCooldown { get; private init; } = 30;
  public float FlightSpeed { get; private init; } = 540f;
  public float FlightAcceleration { get; private init; } = 3200f;

  public bool GrapplePull { get; private init; } = false;
  public bool GrappleSwing { get; private init; } = false;
  public bool GrappleAttack { get; private init; } = false;
  public bool GrappleNeutralUp { get; private init; } = false;
  public float GrappleRange { get; private init; } = 800;
  public float GrappleAimCos { get; private init; } = 0.65f;
  public float GrappleAttachX { get; private init; } = 0;
  public float GrappleAttachY { get; private init; } = 0;
  public float PullAcceleration { get; private init; } = 3600;
  public float PullSpeed { get; private init; } = 1050;
  public float PullStop { get; private init; } = 80;
  public bool PullAutoRelease { get; private init; } = true;
  public float RopeMin { get; private init; } = 80;
  public float RopeMax { get; private init; } = 800;
  public float RopeInitial { get; private init; } = 0;
  public float RopeReelSpeed { get; private init; } = 200;
  public float RopePump { get; private init; } = 850;
  public float RopeGravity { get; private init; } = 1;
  public float RopeTangentCap { get; private init; } = 1200;
  public int GrappleCooldown { get; private init; } = 18;
  public int GrappleTicks { get; private init; } = 0;
  public string GrappleTag { get; private init; } = "";
  public bool GrappleRecharge { get; private init; } = true;
  public int GrappleUses { get; private init; } = 0;
  public bool GravityFlip { get; private init; } = false;
  public bool GravityZones { get; private init; } = false;
  public bool GravityStartsUp { get; private init; } = false;
  public float InvertedGravity { get; private init; } = 1;
  public int FlipCooldown { get; private init; } = 24;
  public int FlipUses { get; private init; } = 1;
  public string FlipVelocity { get; private init; } = "preserve";
  public bool SurfaceCrawl { get; private init; } = false;
  public bool CrawlWalls { get; private init; } = true;
  public bool CrawlCeiling { get; private init; } = true;
  public bool CrawlAttack { get; private init; } = false;
  public float SurfaceSpeed { get; private init; } = 290;
  public float SurfaceReach { get; private init; } = 18;
  public float SurfaceJump { get; private init; } = 560;
  public int SurfaceLock { get; private init; } = 10;
  public int SurfaceCooldown { get; private init; } = 18;
  public int SurfaceTicks { get; private init; } = 0;
  public int SurfaceUses { get; private init; } = 0;

  public bool UsesExoticTraversal => GrapplePull || GrappleSwing || GravityFlip || GravityZones || SurfaceCrawl;

  public static TraversalSettings Resolve(params (string Source, TraversalPatch? Patch)[] layers) {
    TraversalSettings result = new();
    var sources = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (var (source, patch) in layers) {
      if (patch is null) continue;
      Validate(patch, source);
      result = result with {
        AirJumps = Apply(patch.AirJumps, result.AirJumps, nameof(AirJumps)),
        AirJumpSpeed = Apply(patch.AirJumpSpeed, result.AirJumpSpeed, nameof(AirJumpSpeed)),
        AirJumpVariable = Apply(patch.AirJumpVariable, result.AirJumpVariable, nameof(AirJumpVariable)),
        RefillOnBounce = Apply(patch.RefillOnBounce, result.RefillOnBounce, nameof(RefillOnBounce)),
        RefillInRegion = Apply(patch.RefillInRegion, result.RefillInRegion, nameof(RefillInRegion)),
        RefillOnWall = Apply(patch.RefillOnWall, result.RefillOnWall, nameof(RefillOnWall)),
        GroundDash = Apply(patch.GroundDash, result.GroundDash, nameof(GroundDash)),
        AirDashes = Apply(patch.AirDashes, result.AirDashes, nameof(AirDashes)),
        EightWayDash = Apply(patch.EightWayDash, result.EightWayDash, nameof(EightWayDash)),
        DashSteer = Apply(patch.DashSteer, result.DashSteer, nameof(DashSteer)),
        DashSpeed = Apply(patch.DashSpeed, result.DashSpeed, nameof(DashSpeed)),
        DashGravity = Apply(patch.DashGravity, result.DashGravity, nameof(DashGravity)),
        DashTicks = Apply(patch.DashTicks, result.DashTicks, nameof(DashTicks)),
        DashCooldown = Apply(patch.DashCooldown, result.DashCooldown, nameof(DashCooldown)),
        CrouchHeight = Apply(patch.CrouchHeight, result.CrouchHeight, nameof(CrouchHeight)),
        CrouchHurtHeight = Apply(patch.CrouchHurtHeight, result.CrouchHurtHeight, nameof(CrouchHurtHeight)),
        CrawlSpeed = Apply(patch.CrawlSpeed, result.CrawlSpeed, nameof(CrawlSpeed)),
        Slide = Apply(patch.Slide, result.Slide, nameof(Slide)),
        SlideTicks = Apply(patch.SlideTicks, result.SlideTicks, nameof(SlideTicks)),
        SlideDecay = Apply(patch.SlideDecay, result.SlideDecay, nameof(SlideDecay)),
        WallSlide = Apply(patch.WallSlide, result.WallSlide, nameof(WallSlide)),
        WallJump = Apply(patch.WallJump, result.WallJump, nameof(WallJump)),
        WallHold = Apply(patch.WallHold, result.WallHold, nameof(WallHold)),
        WallFall = Apply(patch.WallFall, result.WallFall, nameof(WallFall)),
        WallJumpX = Apply(patch.WallJumpX, result.WallJumpX, nameof(WallJumpX)),
        WallJumpY = Apply(patch.WallJumpY, result.WallJumpY, nameof(WallJumpY)),
        WallLock = Apply(patch.WallLock, result.WallLock, nameof(WallLock)),
        WallCooldown = Apply(patch.WallCooldown, result.WallCooldown, nameof(WallCooldown)),
        Ledge = Apply(patch.Ledge, result.Ledge, nameof(Ledge)),
        AutoLedge = Apply(patch.AutoLedge, result.AutoLedge, nameof(AutoLedge)),
        LedgeReach = Apply(patch.LedgeReach, result.LedgeReach, nameof(LedgeReach)),
        LedgeHeight = Apply(patch.LedgeHeight, result.LedgeHeight, nameof(LedgeHeight)),
        MantleTicks = Apply(patch.MantleTicks, result.MantleTicks, nameof(MantleTicks)),
        Climb = Apply(patch.Climb, result.Climb, nameof(Climb)),
        ClimbSpeed = Apply(patch.ClimbSpeed, result.ClimbSpeed, nameof(ClimbSpeed)),
        ClimbAttack = Apply(patch.ClimbAttack, result.ClimbAttack, nameof(ClimbAttack)),
        ClimbCarry = Apply(patch.ClimbCarry, result.ClimbCarry, nameof(ClimbCarry)),
        Swim = Apply(patch.Swim, result.Swim, nameof(Swim)),
        SwimAttack = Apply(patch.SwimAttack, result.SwimAttack, nameof(SwimAttack)),
        SwimCarry = Apply(patch.SwimCarry, result.SwimCarry, nameof(SwimCarry)),
        WaterGravity = Apply(patch.WaterGravity, result.WaterGravity, nameof(WaterGravity)),
        SwimSpeedX = Apply(patch.SwimSpeedX, result.SwimSpeedX, nameof(SwimSpeedX)),
        SwimSpeedY = Apply(patch.SwimSpeedY, result.SwimSpeedY, nameof(SwimSpeedY)),
        SwimAcceleration = Apply(patch.SwimAcceleration, result.SwimAcceleration, nameof(SwimAcceleration)),
        WaterDrag = Apply(patch.WaterDrag, result.WaterDrag, nameof(WaterDrag)),
        BreachSpeed = Apply(patch.BreachSpeed, result.BreachSpeed, nameof(BreachSpeed)),
        Charge = Apply(patch.Charge, result.Charge, nameof(Charge)),
        ChargeTicks = Apply(patch.ChargeTicks, result.ChargeTicks, nameof(ChargeTicks)),
        ChargeMin = Apply(patch.ChargeMin, result.ChargeMin, nameof(ChargeMin)),
        ChargeMax = Apply(patch.ChargeMax, result.ChargeMax, nameof(ChargeMax)),
        Slam = Apply(patch.Slam, result.Slam, nameof(Slam)),
        SlamSpeed = Apply(patch.SlamSpeed, result.SlamSpeed, nameof(SlamSpeed)),
        SlamRecovery = Apply(patch.SlamRecovery, result.SlamRecovery, nameof(SlamRecovery)),
        SlamDamage = Apply(patch.SlamDamage, result.SlamDamage, nameof(SlamDamage)),
        Glide = Apply(patch.Glide, result.Glide, nameof(Glide)),
        GlideGravity = Apply(patch.GlideGravity, result.GlideGravity, nameof(GlideGravity)),
        GlideFall = Apply(patch.GlideFall, result.GlideFall, nameof(GlideFall)),
        GlideControl = Apply(patch.GlideControl, result.GlideControl, nameof(GlideControl)),
        Hover = Apply(patch.Hover, result.Hover, nameof(Hover)),
        HoverTicks = Apply(patch.HoverTicks, result.HoverTicks, nameof(HoverTicks)),
        Flight = Apply(patch.Flight, result.Flight, nameof(Flight)),
        UnlimitedFlight = Apply(patch.UnlimitedFlight, result.UnlimitedFlight, nameof(UnlimitedFlight)),
        FlightTicks = Apply(patch.FlightTicks, result.FlightTicks, nameof(FlightTicks)),
        FlightCooldown = Apply(patch.FlightCooldown, result.FlightCooldown, nameof(FlightCooldown)),
        FlightSpeed = Apply(patch.FlightSpeed, result.FlightSpeed, nameof(FlightSpeed)),
        FlightAcceleration = Apply(patch.FlightAcceleration, result.FlightAcceleration, nameof(FlightAcceleration)),
        GrapplePull = Apply(patch.GrapplePull, result.GrapplePull, nameof(GrapplePull)),
        GrappleSwing = Apply(patch.GrappleSwing, result.GrappleSwing, nameof(GrappleSwing)),
        GrappleAttack = Apply(patch.GrappleAttack, result.GrappleAttack, nameof(GrappleAttack)),
        GrappleNeutralUp = Apply(patch.GrappleNeutralUp, result.GrappleNeutralUp, nameof(GrappleNeutralUp)),
        GrappleRange = Apply(patch.GrappleRange, result.GrappleRange, nameof(GrappleRange)),
        GrappleAimCos = Apply(patch.GrappleAimCos, result.GrappleAimCos, nameof(GrappleAimCos)),
        GrappleAttachX = Apply(patch.GrappleAttachX, result.GrappleAttachX, nameof(GrappleAttachX)),
        GrappleAttachY = Apply(patch.GrappleAttachY, result.GrappleAttachY, nameof(GrappleAttachY)),
        PullAcceleration = Apply(patch.PullAcceleration, result.PullAcceleration, nameof(PullAcceleration)),
        PullSpeed = Apply(patch.PullSpeed, result.PullSpeed, nameof(PullSpeed)),
        PullStop = Apply(patch.PullStop, result.PullStop, nameof(PullStop)),
        PullAutoRelease = Apply(patch.PullAutoRelease, result.PullAutoRelease, nameof(PullAutoRelease)),
        RopeMin = Apply(patch.RopeMin, result.RopeMin, nameof(RopeMin)),
        RopeMax = Apply(patch.RopeMax, result.RopeMax, nameof(RopeMax)),
        RopeInitial = Apply(patch.RopeInitial, result.RopeInitial, nameof(RopeInitial)),
        RopeReelSpeed = Apply(patch.RopeReelSpeed, result.RopeReelSpeed, nameof(RopeReelSpeed)),
        RopePump = Apply(patch.RopePump, result.RopePump, nameof(RopePump)),
        RopeGravity = Apply(patch.RopeGravity, result.RopeGravity, nameof(RopeGravity)),
        RopeTangentCap = Apply(patch.RopeTangentCap, result.RopeTangentCap, nameof(RopeTangentCap)),
        GrappleCooldown = Apply(patch.GrappleCooldown, result.GrappleCooldown, nameof(GrappleCooldown)),
        GrappleTicks = Apply(patch.GrappleTicks, result.GrappleTicks, nameof(GrappleTicks)),
        GrappleTag = ApplyText(patch.GrappleTag, result.GrappleTag, nameof(GrappleTag)),
        GrappleRecharge = Apply(patch.GrappleRecharge, result.GrappleRecharge, nameof(GrappleRecharge)),
        GrappleUses = Apply(patch.GrappleUses, result.GrappleUses, nameof(GrappleUses)),
        GravityFlip = Apply(patch.GravityFlip, result.GravityFlip, nameof(GravityFlip)),
        GravityZones = Apply(patch.GravityZones, result.GravityZones, nameof(GravityZones)),
        GravityStartsUp = Apply(patch.GravityStartsUp, result.GravityStartsUp, nameof(GravityStartsUp)),
        InvertedGravity = Apply(patch.InvertedGravity, result.InvertedGravity, nameof(InvertedGravity)),
        FlipCooldown = Apply(patch.FlipCooldown, result.FlipCooldown, nameof(FlipCooldown)),
        FlipUses = Apply(patch.FlipUses, result.FlipUses, nameof(FlipUses)),
        FlipVelocity = ApplyText(patch.FlipVelocity, result.FlipVelocity, nameof(FlipVelocity)),
        SurfaceCrawl = Apply(patch.SurfaceCrawl, result.SurfaceCrawl, nameof(SurfaceCrawl)),
        CrawlWalls = Apply(patch.CrawlWalls, result.CrawlWalls, nameof(CrawlWalls)),
        CrawlCeiling = Apply(patch.CrawlCeiling, result.CrawlCeiling, nameof(CrawlCeiling)),
        CrawlAttack = Apply(patch.CrawlAttack, result.CrawlAttack, nameof(CrawlAttack)),
        SurfaceSpeed = Apply(patch.SurfaceSpeed, result.SurfaceSpeed, nameof(SurfaceSpeed)),
        SurfaceReach = Apply(patch.SurfaceReach, result.SurfaceReach, nameof(SurfaceReach)),
        SurfaceJump = Apply(patch.SurfaceJump, result.SurfaceJump, nameof(SurfaceJump)),
        SurfaceLock = Apply(patch.SurfaceLock, result.SurfaceLock, nameof(SurfaceLock)),
        SurfaceCooldown = Apply(patch.SurfaceCooldown, result.SurfaceCooldown, nameof(SurfaceCooldown)),
        SurfaceTicks = Apply(patch.SurfaceTicks, result.SurfaceTicks, nameof(SurfaceTicks)),
        SurfaceUses = Apply(patch.SurfaceUses, result.SurfaceUses, nameof(SurfaceUses)),
      };

      string ApplyText(string? value, string inherited, string field) {
        if (value is null) return inherited;
        sources[field] = source;
        return value;
      }
      T Apply<T>(T? value, T inherited, string field) where T : struct {
        if (value is not T authored) return inherited;
        sources[field] = source;
        return authored;
      }
    }
    if (result.ChargeMin > result.ChargeMax || result.Slide && result.CrouchHeight == 0 ||
        result.UnlimitedFlight && !result.Flight)
      throw new InvalidDataException("Traversal: incompatible charge, slide or flight settings.");
    if (result.RopeMin > result.RopeMax ||
        result.RopeInitial != 0 && (result.RopeInitial < result.RopeMin || result.RopeInitial > result.RopeMax) ||
        result.GravityStartsUp && !result.GravityFlip && !result.GravityZones ||
        result.SurfaceCrawl && !result.CrawlWalls && !result.CrawlCeiling ||
        result.GrappleSwing && result.GrappleRange < result.RopeMin ||
        result.GrapplePull && result.PullStop >= result.GrappleRange)
      throw new InvalidDataException("Traversal: incompatible grapple, gravity or surface settings.");
    return result with { Sources = sources.Count == 0 ? "engine" : string.Join(", ", sources.GroupBy(pair => pair.Value)
      .Select(group => $"{group.Key}: {string.Join("/", group.Select(pair => pair.Key))}")) };
  }

  internal static void Validate(TraversalPatch patch, string source) {
    Range(patch.AirJumps, 0, 8, nameof(AirJumps));
    Range(patch.AirJumpSpeed, 1, 2400, nameof(AirJumpSpeed));
    Range(patch.AirDashes, 0, 8, nameof(AirDashes));
    Range(patch.DashSpeed, 1, 2400, nameof(DashSpeed));
    Range(patch.DashGravity, 0, 2, nameof(DashGravity));
    Range(patch.DashTicks, 1, 180, nameof(DashTicks));
    Range(patch.DashCooldown, 0, 600, nameof(DashCooldown));
    Range(patch.CrouchHeight, 0, 512, nameof(CrouchHeight));
    Range(patch.CrouchHurtHeight, 0, 512, nameof(CrouchHurtHeight));
    Range(patch.CrawlSpeed, 0, 2400, nameof(CrawlSpeed));
    Range(patch.SlideTicks, 1, 180, nameof(SlideTicks));
    Range(patch.SlideDecay, 1, 24000, nameof(SlideDecay));
    Range(patch.WallFall, 1, 2400, nameof(WallFall));
    Range(patch.WallJumpX, 1, 2400, nameof(WallJumpX));
    Range(patch.WallJumpY, 1, 2400, nameof(WallJumpY));
    Range(patch.WallLock, 0, 120, nameof(WallLock));
    Range(patch.WallCooldown, 0, 120, nameof(WallCooldown));
    Range(patch.LedgeReach, 1, 64, nameof(LedgeReach));
    Range(patch.LedgeHeight, 1, 192, nameof(LedgeHeight));
    Range(patch.MantleTicks, 2, 120, nameof(MantleTicks));
    Range(patch.ClimbSpeed, 1, 1200, nameof(ClimbSpeed));
    Range(patch.WaterGravity, 0, 2, nameof(WaterGravity));
    Range(patch.SwimSpeedX, 1, 1200, nameof(SwimSpeedX));
    Range(patch.SwimSpeedY, 1, 1200, nameof(SwimSpeedY));
    Range(patch.SwimAcceleration, 1, 24000, nameof(SwimAcceleration));
    Range(patch.WaterDrag, 0, 60, nameof(WaterDrag));
    Range(patch.BreachSpeed, 1, 2400, nameof(BreachSpeed));
    Range(patch.ChargeTicks, 1, 180, nameof(ChargeTicks));
    Range(patch.ChargeMin, 1, 2400, nameof(ChargeMin));
    Range(patch.ChargeMax, 1, 2400, nameof(ChargeMax));
    Range(patch.SlamSpeed, 1, 2400, nameof(SlamSpeed));
    Range(patch.SlamRecovery, 0, 120, nameof(SlamRecovery));
    Range(patch.SlamDamage, 0, 1000, nameof(SlamDamage));
    Range(patch.GlideGravity, 0, 2, nameof(GlideGravity));
    Range(patch.GlideFall, 1, 2400, nameof(GlideFall));
    Range(patch.GlideControl, 0, 2, nameof(GlideControl));
    Range(patch.HoverTicks, 1, 600, nameof(HoverTicks));
    Range(patch.FlightTicks, 1, 1200, nameof(FlightTicks));
    Range(patch.FlightCooldown, 0, 600, nameof(FlightCooldown));
    Range(patch.FlightSpeed, 1, 2400, nameof(FlightSpeed));
    Range(patch.FlightAcceleration, 1, 24000, nameof(FlightAcceleration));

    Range(patch.GrappleRange, 16, 2400, nameof(GrappleRange));
    Range(patch.GrappleAimCos, 0, 1, nameof(GrappleAimCos));
    Range(patch.GrappleAttachX, -0.45f, 0.45f, nameof(GrappleAttachX));
    Range(patch.GrappleAttachY, -0.45f, 0.45f, nameof(GrappleAttachY));
    Range(patch.PullAcceleration, 1, 24000, nameof(PullAcceleration));
    Range(patch.PullSpeed, 1, 2400, nameof(PullSpeed));
    Range(patch.PullStop, 8, 2400, nameof(PullStop));
    Range(patch.RopeMin, 8, 2400, nameof(RopeMin));
    Range(patch.RopeMax, 8, 2400, nameof(RopeMax));
    Range(patch.RopeInitial, 0, 2400, nameof(RopeInitial));
    Range(patch.RopeReelSpeed, 0, 1200, nameof(RopeReelSpeed));
    Range(patch.RopePump, 0, 12000, nameof(RopePump));
    Range(patch.RopeGravity, 0, 4, nameof(RopeGravity));
    Range(patch.RopeTangentCap, 1, 2400, nameof(RopeTangentCap));
    Range(patch.GrappleCooldown, 0, 3600, nameof(GrappleCooldown));
    Range(patch.GrappleTicks, 0, 3600, nameof(GrappleTicks));
    if (patch.GrappleTag is { Length: > 0 } tag) CombatValidation.Id(tag);
    Range(patch.GrappleUses, 0, 32, nameof(GrappleUses));
    Range(patch.InvertedGravity, 0.05f, 4, nameof(InvertedGravity));
    Range(patch.FlipCooldown, 0, 3600, nameof(FlipCooldown));
    Range(patch.FlipUses, 0, 32, nameof(FlipUses));
    if (patch.FlipVelocity is not (null or "preserve" or "reflect" or "clear"))
      throw new InvalidDataException($"{source}: invalid flip velocity policy.");
    Range(patch.SurfaceSpeed, 1, 1200, nameof(SurfaceSpeed));
    Range(patch.SurfaceReach, 0, 64, nameof(SurfaceReach));
    Range(patch.SurfaceJump, 1, 2400, nameof(SurfaceJump));
    Range(patch.SurfaceLock, 0, 120, nameof(SurfaceLock));
    Range(patch.SurfaceCooldown, 0, 3600, nameof(SurfaceCooldown));
    Range(patch.SurfaceTicks, 0, 3600, nameof(SurfaceTicks));
    Range(patch.SurfaceUses, 0, 32, nameof(SurfaceUses));

    void Range(float? value, float min, float max, string name) {
      if (value is float number && (!float.IsFinite(number) || number < min || number > max))
        throw new InvalidDataException($"{source}: traversal {name} must be in [{min}, {max}].");
    }
  }
}
