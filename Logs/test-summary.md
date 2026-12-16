### Tests EditMode: OK

55/55 passed, 0 failed, 0 skipped

- ✅ `ElectricRide.Tests.AdminScooterTests.AdminScooter_IsTheFastest_AndIsNeverSold`  
  Sovereign GP: estimated top 178.2 km/h
- ✅ `ElectricRide.Tests.AudioTests.EveryRadioTrack_IsInTheGame_AndLongEnough`  
  radio ÉLECTRO: Neon Avenue (94 s)  
  radio ÉLECTRO: Volt Runner (89 s)  
  radio CHILL: Dimanche au parc (96 s)  
  radio CHILL: Rue des Lilas (101 s)  
  radio HIP-HOP: Bitume (107 s)  
  radio HIP-HOP: Boulevard (112 s)  
  radio ROCK: Pleine charge (91 s)  
  radio ROCK: Survolté (98 s)
- ✅ `ElectricRide.Tests.AudioTests.MotorClips_AreSeamlessOneSecondLoops`
- ✅ `ElectricRide.Tests.AudioTests.MotorPitch_FollowsTheWheel_AndStaysInRange`
- ✅ `ElectricRide.Tests.CatalogTests.Catalog_HasAllFiveCategories_AndUniqueIds`
- ✅ `ElectricRide.Tests.CatalogTests.Prices_GrowWithCategory`
- ✅ `ElectricRide.Tests.CatalogTests.Specs_HavePhysicallySaneValues`
- ✅ `ElectricRide.Tests.CatalogTests.Starter_IsFree_AndLimitedTo25`
- ✅ `ElectricRide.Tests.CatalogTests.TopSpeeds_StayInsideTheirCategoryBand`
- ✅ `ElectricRide.Tests.CustomLabPartsTests.EveryModel_HasEveryPart_InBothDetailLevels`
- ✅ `ElectricRide.Tests.CustomLabPartsTests.FactoryParts_AreFree_AndThePerformancePartsHelp`
- ✅ `ElectricRide.Tests.CustomLabPartsTests.ModelParts_AreRecognised`
- ✅ `ElectricRide.Tests.DrivingAndMissionTests.Accepting_SetsTheGps_OnThePickup_AndAbandoning_ClearsIt`
- ✅ `ElectricRide.Tests.DrivingAndMissionTests.Board_OffersEveryKindOfJob_WithSensibleRewards`
- ✅ `ElectricRide.Tests.DrivingAndMissionTests.Condition_IsSavedPerScooter`
- ✅ `ElectricRide.Tests.DrivingAndMissionTests.Damage_GrowsWithTheImpact_AndStaysBounded`
- ✅ `ElectricRide.Tests.DrivingAndMissionTests.DeadZone_And_BrakeButton_GiveNoThrottle`
- ✅ `ElectricRide.Tests.DrivingAndMissionTests.LongerJobs_PayMore`
- ✅ `ElectricRide.Tests.DrivingAndMissionTests.RepairCost_IsFree_WhenNew_AndGrowsWithDamage_AndThePrice`
- ✅ `ElectricRide.Tests.DrivingAndMissionTests.Steering_FollowsTheCamera_NotTheScreen`
- ✅ `ElectricRide.Tests.DrivingAndMissionTests.Stick_Back_Brakes_ThenReversesOnceStopped`
- ✅ `ElectricRide.Tests.DrivingAndMissionTests.Stick_Right_TurnsRight_AndLeft_TurnsLeft`
- ✅ `ElectricRide.Tests.DrivingAndMissionTests.Stick_SlightlyOffUp_StillHoldsTheScooterHeading_WhileTheCameraLags`
- ✅ `ElectricRide.Tests.DrivingAndMissionTests.Stick_Up_RidesStraight_AtFullThrottle`
- ✅ `ElectricRide.Tests.MeshDataTests.Box_FacesPointOutwards`
- ✅ `ElectricRide.Tests.MeshDataTests.Box_Has24Vertices_36Indices_UnitNormals`
- ✅ `ElectricRide.Tests.MeshDataTests.Cylinder_FacesPointOutwards`
- ✅ `ElectricRide.Tests.MeshDataTests.Joystick_ForwardAccelerates_BackBrakes_ThenReverses`
- ✅ `ElectricRide.Tests.MeshDataTests.PhoneSettings_ReduceAccelerationAndPower_NotBelowLimits`
- ✅ `ElectricRide.Tests.MeshDataTests.Profile_LevelsMoneyAndDistance`
- ✅ `ElectricRide.Tests.MeshDataTests.Textures_AreGeneratedAtRequestedSize`
- ✅ `ElectricRide.Tests.MotorModelTests.EmptyBattery_NoForce`
- ✅ `ElectricRide.Tests.MotorModelTests.EveryModel_CanReachItsTopSpeed`
- ✅ `ElectricRide.Tests.MotorModelTests.Force_DecreasesWithSpeed_AndIsZeroAtLimit`
- ✅ `ElectricRide.Tests.MotorModelTests.Force_IsTorqueLimitedAtStandstill`
- ✅ `ElectricRide.Tests.MotorModelTests.NoThrottle_NoForce`
- ✅ `ElectricRide.Tests.MotorModelTests.Steering_NarrowsWithSpeed`
- ✅ `ElectricRide.Tests.OwnerAccessTests.AdminActions_NeedTheOwnerAccess`
- ✅ `ElectricRide.Tests.OwnerAccessTests.AProfileFromAnotherPhone_CannotKeepTheAdminScooter`
- ✅ `ElectricRide.Tests.OwnerAccessTests.KeyDerivation_MatchesTheTool`
- ✅ `ElectricRide.Tests.OwnerAccessTests.RealVault_IsWellFormed_AndCommonCodesFail`
- ✅ `ElectricRide.Tests.OwnerAccessTests.RightCode_Unlocks_WrongCodes_DoNot_AndRepeatedGuessesLockOut`
- ✅ `ElectricRide.Tests.OwnerAccessTests.Sha256_MatchesTheStandard`
- ✅ `ElectricRide.Tests.OwnerAccessTests.TheDevice_KeepsTheKey_NotTheCode`
- ✅ `ElectricRide.Tests.ScooterModelTests.EveryCatalogScooter_HasADetailedModel_WithAllMovingParts`
- ✅ `ElectricRide.Tests.ScooterModelTests.Handlebar_AndDeck_MatchThePhysics`
- ✅ `ElectricRide.Tests.ScooterModelTests.Triangles_FaceOutwards_AndBudgetsFitMobile`  
  volt_s1: at most 51940 triangles close up, 15018 far away  
  breeze_9: at most 52698 triangles close up, 15052 far away  
  cityhop_10: at most 55538 triangles close up, 16446 far away  
  pulse_10: at most 55692 triangles close up, 17149 far away  
  metro_max: at most 57590 triangles close up, 18983 far away  
  ranger_10: at most 55154 triangles close up, 19558 far away  
  storm_gt: at most 61568 triangles close up, 20120 far away  
  vortex_11: at most 60458 triangles close up, 20121 far away  
  apex_dual: at most 60566 triangles close up, 20342 far away  
  titan_x: at most 56542 triangles close up, 21684 far away  
  thunderbolt: at most 58916 triangles close up, 21672 far away  
  goliath_13: at most 58244 triangles close up, 21663 far away  
  hyperion_r: at most 59824 triangles close up, 21991 far away  
  overdrive_zero: at most 60784 triangles close up, 21605 far away  
  sovereign_gp: at most 64612 triangles close up, 20477 far away
- ✅ `ElectricRide.Tests.ScooterModelTests.Wheels_MatchThePhysicsRadius`
- ✅ `ElectricRide.Tests.StemLedTests.OnlyTheBigModels_HaveStemLedStrips_InTheirModel`
- ✅ `ElectricRide.Tests.StemLedTests.Switch_WorksOnlyOnBigModels_AndRoundTripsThroughTheTuning`
- ✅ `ElectricRide.Tests.UpdateServiceTests.Picks_TheNewestPublishedFile_ForThisPlatform`
- ✅ `ElectricRide.Tests.UpdateServiceTests.Versions_CompareAsNumbers`
- ✅ `ElectricRide.Tests.WeatherTests.Seasons_FollowTheCalendar`
- ✅ `ElectricRide.Tests.WeatherTests.Snow_OnlyInWinter_StormsMostInSummer_AndEveryKindHappens`
- ✅ `ElectricRide.Tests.WeatherTests.Winter_IsCold_SummerIsHot_AndAfternoonsWarmerThanDawn`

### Tests PlayMode: OK

39/39 passed, 0 failed, 0 skipped

- ✅ `ElectricRide.Tests.BurnoutTests.BrakeHeld_AndThrottle_BurnsOnTheSpot`  
  burn on the spot: moved 0.00 m, rear wheel 95 rad/s, intensity 1.00
- ✅ `ElectricRide.Tests.BurnoutTests.HardStart_Burns_OnlyOnPowerfulScooters_ThenPullsAway`  
  burn at a hard start: storm_gt 0.44 s (peak 0.94), then 35 km/h after 3 s; volt_s1 0.00 s
- ✅ `ElectricRide.Tests.CustomLabAdminTests.Admin_InfiniteBattery_OnlyWithTheOwnerAccess`  
  battery with the admin switch: 100.0 %
- ✅ `ElectricRide.Tests.CustomLabAdminTests.CompetitionModel_KeepsItsVisor_InsteadOfAWindscreen`
- ✅ `ElectricRide.Tests.CustomLabAdminTests.Parts_AppearOnTheModel_AndSwapWithoutRebuilding`  
  top case (0.00, 0.47, 4.46) size (0.34, 0.33, 0.31), windscreen (0.00, 1.22, 5.28) size (0.33, 0.51, 0.22)
- ✅ `ElectricRide.Tests.CustomLabAdminTests.PerformanceParts_ChangeTheRide`  
  0-45 km/h: stock 5.04 s, stage 3 3.86 s; tops 53.9 / 54.1 km/h, min up 1.00  
  braking from 53.9/54.1 km/h: stock 16.9 m, upgraded 14.2 m
- ✅ `ElectricRide.Tests.CustomLabAdminTests.SovereignGP_Reaches180_StaysStable_AndStops`  
  Sovereign GP: max 178.1 km/h, 0-100 in 3.90 s, braking from 178.1 km/h in 101.6 m, min up 0.99
- ✅ `ElectricRide.Tests.CustomLabAdminTests.Turntables_AreWhite_AndTurnByHand`
- ✅ `ElectricRide.Tests.OnFootTests.Sprint_IsFaster_EmptiesTheEnergy_ThenRefills`  
  on foot: run 5.2 m/s, sprint 7.8 m/s, energy empty after 6.0 s of sprint  
  energy 0.00 -> 0.36 after 2.5 s of rest
- ✅ `ElectricRide.Tests.OnFootTests.Tap_Jumps_AndTheJumpAnimationPlays`  
  jump: 0.46 m high, jump animation played
- ✅ `ElectricRide.Tests.OnFootTests.Woman_IsHerOwnBody_WithTheChosenHair_AndSwitchesBack`  
  woman: head joint 1.54 m, hair meshes shown: Hair, HairTail  
  man: head joint 1.64 m
- ✅ `ElectricRide.Tests.PetTests.Companion_FollowsThePlayer_AndRidesInTheBasket`  
  dog 1.68 m from the player after 4 s
- ✅ `ElectricRide.Tests.PetTests.EverySpecies_IsBuilt_WithItsMovingParts_AndWalks`  
  dog: 0.25 x 0.60 x 0.85 m  
  cat: 0.20 x 0.47 x 0.63 m  
  rabbit: 0.19 x 0.39 x 0.39 m
- ✅ `ElectricRide.Tests.PlayerAndCityTests.Character_IsTheMotionCapturedHuman_FacingForward`  
  character: ankles 0.11 m, hips 1.01 m, head joint 1.68 m above the ground
- ✅ `ElectricRide.Tests.PlayerAndCityTests.City_Builds_WithAFreeSpawnPoint`  
  city: 1344 renderers, 2202 colliders  
  city vertices: 655359
- ✅ `ElectricRide.Tests.PlayerAndCityTests.City_Shops_AreReachableFromTheStreet`
- ✅ `ElectricRide.Tests.PlayerAndCityTests.DetailedModel_IsUsed_WithLods_AndTheDashboardLightsUpWhenRiding`
- ✅ `ElectricRide.Tests.PlayerAndCityTests.HittingAWall_ThrowsTheRiderOff_WhoGetsBackUp`  
  crash: 40 km/h before the wall, impact 11.2 m/s, state Fallen  
  back on foot after 4.5 s
- ✅ `ElectricRide.Tests.PlayerAndCityTests.Player_MountsAndDismounts`
- ✅ `ElectricRide.Tests.PlayerAndCityTests.Player_WalksForward_WithTheJoystick`  
  walked to z = 7.80
- ✅ `ElectricRide.Tests.PlayerAndCityTests.Riding_HandsOnGrips_FeetOnDeck`  
  riding pose: hands 0.06/0.06 m from the grips, feet 0.14/0.14 m from the deck marks
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.Braking_StopsFrom25WithinNineMeters`  
  braking distance 5.54 m in 1.36 s
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.Cornering_TurnsAndLeansWithoutFalling`  
  turned 294 deg, max roll 13.0, side slip 0.05 m/s, min up 0.97
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.EcoMode_LimitsSpeed`
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.FastCornering_HoldsTheLine_WithinComfortableGrip`  
  fast turn: 106 deg, lateral 6.15 m/s2, slip 0.07 m/s, roll 17.6
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.Kerb_IsClimbed_AtCitySpeed_WithoutAFall(0.0f)`  
  kerb at 0 deg: 15.5 km/h at the edge, z 52.1 m, root y 0.080, min up 1.00, crash False
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.Kerb_IsClimbed_AtCitySpeed_WithoutAFall(35.0f)`  
  kerb at 35 deg: 15.6 km/h at the edge, z 42.6 m, root y 0.080, min up 1.00, crash False
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.PerformanceModels_ReachTheirTopSpeed("pulse_10")`  
  pulse_10: max 31.2 / 32 km/h, min up 1.00
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.PerformanceModels_ReachTheirTopSpeed("storm_gt")`  
  storm_gt: max 53.9 / 55 km/h, min up 1.00
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.PerformanceModels_ReachTheirTopSpeed("titan_x")`  
  titan_x: max 88.6 / 90 km/h, min up 1.00
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.PerformanceModels_ReachTheirTopSpeed("overdrive_zero")`  
  overdrive_zero: max 148.1 / 150 km/h, min up 1.00
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.PerformanceModels_ReachTheirTopSpeed("sovereign_gp")`  
  sovereign_gp: max 178.1 / 180 km/h, min up 1.00
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.Riding_UsesBattery_AndCountsDistance`
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.VoltS1_ReachesButNeverExceeds25`  
  Volt S1 final 24.3 km/h, max 24.3 km/h
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.Wall_StopsTheScooter_NoTunnelling`  
  max z 38.94 m, wall front at 39.5 m, final speed 0.0 km/h
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.Wheelie_LiftsTheFrontWheel_ThenLandsSafely`  
  wheelie max pitch 19.7, held 17.7..19.7, rise rate 45 deg/s, landing rate 48 deg/s, final pitch 0.2
- ✅ `ElectricRide.Tests.ScooterPhysicsTests.Wheels_StayOnGround_AndScooterStaysUpright`  
  grounded 100.0 %, max roll 0.0, max pitch 0.1
- ✅ `ElectricRide.Tests.ShopTests.EveryShop_CanBeWalkedInto_FromTheStreetToTheCounter`  
  showroom: door (20.05, 0.08, -62.00), counter (25.75, 0.08, -71.50), 'ACHETER'  
  atelier: door (78.05, 0.08, -33.00), counter (82.75, 0.08, -23.50), 'RÉPARER'  
  custom: door (78.05, 0.08, 32.50), counter (83.55, 0.08, 33.50), 'PERSONNALISER'  
  clothes: door (20.05, 0.08, 55.00), counter (30.55, 0.08, 56.30), 'ESSAYER'  
  depot: door (124.00, 0.08, -178.05), counter (129.00, 0.08, -183.35), 'MISSIONS'  
  pets: door (20.05, 0.08, 67.00), counter (22.55, 0.08, 73.90), 'ADOPTER'
- ✅ `ElectricRide.Tests.ShopTests.Shops_HaveStaff_AndScootersOnDisplay`  
  showroom: 13 scooters shown  
  showroom: 13 scooters, 0 job tags, ceiling 4.6 m  
  clothes: 0 scooters, 0 job tags, ceiling 4.2 m  
  pets: 0 scooters, 0 job tags, ceiling 4.2 m  
  atelier: 8 scooters, 5 job tags, ceiling 4.8 m  
  custom: 6 scooters, 0 job tags, ceiling 4.8 m  
  depot: 6 scooters, 0 job tags, ceiling 6.2 m
