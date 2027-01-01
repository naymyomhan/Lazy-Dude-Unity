using LazyDude.Abilities;
using LazyDude.AI;
using LazyDude.Animation;
using LazyDude.EditorTools;
using LazyDude.Gameplay;

[assembly: DataPurpose(typeof(Moveset), "Moveset", "What it does, when, and how often")]
[assembly: DataPurpose(typeof(SensesAsset), "Senses", "What it sees and hears, and how quickly it is sure")]
[assembly: DataPurpose(typeof(StateTree), "State Tree", "The big states: on patrol, in a fight, on the way home")]
[assembly: DataPurpose(typeof(CrowdSettings), "Crowd Settings", "How many attack at once, who waits where")]
[assembly: DataPurpose(typeof(EnvironmentQuery), "Environment Query", "Finds a good place to stand")]
[assembly: DataPurpose(typeof(AttackAsset), "Attack", "One attack: damage, reach, which animation")]
[assembly: DataPurpose(typeof(MontageAsset), "Montage", "Animation cut into sections, with the moments when it hits")]
[assembly: DataPurpose(typeof(AnimationDatabase), "Animation Database", "The clips and what was measured in them")]
[assembly: DataPurpose(typeof(HandPose), "Hand Pose", "How the fingers close")]
[assembly: DataPurpose(typeof(PairedAnimation), "Paired Animation", "Two characters that move together")]
[assembly: DataPurpose(typeof(GameplayAbility), "Ability", "Something that the body can do")]
[assembly: DataPurpose(typeof(GameplayEffect), "Gameplay Effect", "Changes values: takes, heals, makes stronger")]
[assembly: DataPurpose(typeof(GameplayCueLibrary), "Cue Library", "Which effects and sounds belong to what happens")]
[assembly: DataPurpose(typeof(ProjectileAsset), "Projectile", "What flies: how fast, how it turns")]
[assembly: DataPurpose(typeof(HoverAsset), "Hovering Projectiles", "Blades in the air, and when each goes")]
[assembly: DataPurpose(typeof(AreaAsset), "Area", "What strikes on the ground: shape, warning, time")]
[assembly: DataPurpose(typeof(AreaLook), "Area Look", "How an area looks")]
[assembly: DataPurpose(typeof(TrailLook), "Weapon Trail", "The trail behind a blade")]
[assembly: DataPurpose(typeof(ChooserTable), "Chooser", "Picks one of many by conditions")]
[assembly: DataPurpose(typeof(SurfaceLibrary), "Surface Library", "What each ground sounds and looks like")]
