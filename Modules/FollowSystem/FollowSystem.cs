using System;
using System.Threading.Tasks;
using VRCOSC.App.SDK.Modules;
using VRCOSC.App.SDK.Parameters;
using VRCOSC.App.SDK.VRChat;

namespace LuiScreaMedsVRCOSCModules.Modules.FollowSystem;

[ModuleTitle("Follow System Integration")]
[ModuleDescription("An integration for follow system")]
[ModuleType(ModuleType.Integrations)]
[ModulePrefab("Follow System", "https://luistudio.booth.pm/items/8090724")]
public class FollowSystem : Module
{
    bool isTracking = false;
    float proximityOffset = 0f;
    float proximity = 0f;
    float proximityDeadzoneUpper = .85f;
    float proximityDeadzoneLower = .75f;
    float directionL = 0f;
    float directionR = 0f;
    bool directionB = false;

    Direction direction = Direction.Front;

    protected override void OnPreLoad()
    {
        // Deadzone
        CreateSlider(
            Settings.Deadzone,
            "Deadzone",
            "The deadzone of the follow proximity contact receiver.",
            0.1f,
            0.1f,
            0.5f
        );
        // Tracking
        RegisterParameter<bool>(
            Parameters.Tracking,
            "LuiStudio/FollowSystem/OSC/Tracking",
            ParameterMode.Read,
            "Tracking",
            "The tracking status."
        );
        // Proximity
        RegisterParameter<float>(
            Parameters.Proximity,
            "LuiStudio/FollowSystem/OSC/Proximity",
            ParameterMode.Read,
            "Proximity",
            "The target proximity."
        );
        // DirectionL
        RegisterParameter<float>(
            Parameters.DirectionL,
            "LuiStudio/FollowSystem/OSC/DirectionL",
            ParameterMode.Read,
            "Direction L",
            "The proximity value provided by the the left contact receiver."
        );
        // DirectionR
        RegisterParameter<float>(
            Parameters.DirectionR,
            "LuiStudio/FollowSystem/OSC/DirectionR",
            ParameterMode.Read,
            "Direction R",
            "The proximity value provided by the right contact receiver."
        );
        // DirectionB
        RegisterParameter<bool>(
            Parameters.DirectionB,
            "LuiStudio/FollowSystem/OSC/DirectionB",
            ParameterMode.Read,
            "Direction B",
            "The bool value provided by the back contact receiver."
        );
    }

    protected override Task<bool> OnModuleStart()
    {
        Reset();
        return base.OnModuleStart();
    }

    protected override void OnAvatarChange(AvatarConfig? avatarConfig)
    {
        Reset();
        base.OnAvatarChange(avatarConfig);
    }

    protected override void OnRegisteredParameterReceived(RegisteredParameter parameter)
    {
        switch (parameter.Lookup)
        {
            case Parameters.Tracking:
            {
                bool newIsTracking = parameter.GetValue<bool>();
                if (newIsTracking == isTracking) break;

                isTracking = newIsTracking;
                if (isTracking) StartFollow();
                else StopFollow();
                break;
            }
            case Parameters.Proximity:
            {
                float newProximity = parameter.GetValue<float>();
                if (newProximity == proximity) break;

                proximity = newProximity;
                UpdateFollow();
                break;
            }
            case Parameters.DirectionL:
            {
                float newDirectionL = parameter.GetValue<float>();
                if (newDirectionL == directionL) break;

                directionL = newDirectionL;
                UpdateFollow();
                break;
            }
            case Parameters.DirectionR:
            {
                float newDirectionR = parameter.GetValue<float>();
                if (newDirectionR == directionR) break;

                directionR = newDirectionR;
                UpdateFollow();
                break;
            }
            case Parameters.DirectionB:
            {
                bool newDirectionB = parameter.GetValue<bool>();
                if (newDirectionB == directionB) break;

                directionB = newDirectionB;
                UpdateFollow();
                break;
            }
        }
    }

    private void Reset()
    {
        StopFollow();
        isTracking = false;
        proximityOffset = 0f;
        proximity = 0f;
        directionL = 0f;
        directionR = 0f;
        directionB = false;
    }

    private void StartFollow()
    {
        proximityOffset = Math.Max(Math.Min(proximity, .95f), .08f);
        GetPlayer()?.Run();
        UpdateDeadzone();
        UpdateFollow();
    }

    [ModuleUpdate(ModuleUpdateMode.Custom, false, 2000)]
    private void UpdateDeadzone()
    {
        float proximityDeadzone = GetSettingValue<float>(Settings.Deadzone);
        float halfProximityDeadzone = proximityDeadzone / 2;
        proximityDeadzoneUpper = proximityOffset + halfProximityDeadzone;
        proximityDeadzoneLower = proximityOffset - halfProximityDeadzone;
    }

    private void UpdateFollow()
    {
        if (!isTracking) return;

        Direction direction = (directionB, directionL > 0, directionR > 0) switch
        {
            (false, true, false) => Direction.FrontLeft,
            (false, false, true) => Direction.FrontRight,
            (true, true, false) => Direction.BackLeft,
            (true, false, true) => Direction.BackRight,
            (true, false, false) => Direction.Back,
            _ => Direction.Front
        };

        Rotate(direction, directionL, directionR);
        Move(direction, proximity);
    }

    private void Rotate(Direction direction, float left, float right)
    {
        if (this.direction == direction) return;
        this.direction = direction;

        float horizontal = 0f;
        switch (direction)
        {
            case Direction.FrontLeft:
            {
                horizontal = Math.Min(-1f, -.5f - left);
                break;
            }
            case Direction.FrontRight:
            {
                horizontal = Math.Max(1f, .5f + right);
                break;
            }
            case Direction.BackLeft:
            case Direction.Back:
            {
                horizontal = -1f;
                break;
            }
            case Direction.BackRight:
            {
                horizontal = 1f;
                break;
            }
        }

        GetPlayer()?.LookHorizontal(horizontal);
    }

    private void Move(Direction direction, float proximity)
    {
        float distanceMultiplier = MoveDistanceMultiplier(proximity);

        float frontBackMultiplier = direction switch
        {
            Direction.BackLeft or Direction.BackRight or Direction.Back => -1f,
            _ => 1f
        };

        float leftRightMultiplier = direction switch
        {
            Direction.FrontLeft or Direction.BackLeft => -1f,
            Direction.FrontRight or Direction.BackRight => 1f,
            _ => 0f
        };

        float vertical = frontBackMultiplier * distanceMultiplier;
        float horizontal = leftRightMultiplier * distanceMultiplier;

        GetPlayer()?.MoveVertical(vertical);
        GetPlayer()?.MoveHorizontal(horizontal);
    }

    private float MoveDistanceMultiplier(float proximity)
    {
        float multiplier = 0f;
        if (proximity < proximityDeadzoneLower)
        {
            multiplier = .4f;
            if (proximity < proximityDeadzoneLower / 2)
            {
                multiplier += (proximityDeadzoneLower - proximity) / (proximityDeadzoneLower / 2) * .6f;
            }
        }
        else if (proximity > proximityDeadzoneUpper)
        {
            multiplier = -4f;
            if (proximity < proximityDeadzoneUpper + (1 - proximityDeadzoneUpper))
            {
                multiplier -= (proximity - proximityDeadzoneUpper) / (1 - proximityDeadzoneUpper) * .2f;
            }
        }

        multiplier = Math.Clamp(multiplier, -1f, 1f);
        return multiplier;
    }


    private void StopFollow()
    {
        GetPlayer()?.StopRun();
        GetPlayer()?.MoveVertical(0f);
        GetPlayer()?.MoveHorizontal(0f);
        GetPlayer()?.LookHorizontal(0f);
    }
}

enum Parameters
{
    Tracking,
    Proximity,
    DirectionL,
    DirectionR,
    DirectionB
}

enum Direction
{
    Front,
    FrontLeft,
    FrontRight,
    BackLeft,
    BackRight,
    Back
}

enum Settings
{
    Deadzone
}