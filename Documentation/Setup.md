# Running In the beginning

Use Windows, Unity 6000.2.13f1 with the Built-in Render Pipeline, Git for Windows, an Azure Kinect DK and a compatible GPU. Install Azure Kinect Sensor SDK 1.4.1 and Body Tracking SDK 1.1.2. Verify body tracking in the SDK viewer, then close it before launching Unity.

## Prepare the project

Download or clone this repository. Before opening Unity, run the following from the project root in PowerShell.

~~~powershell
.\Tools\Setup.ps1
~~~

The script fetches the Azure Kinect Examples integration and extOSC scripts from a pinned revision of [my earlier project](https://github.com/efremx/Boids-Kinect-OSC/tree/9778120a07a629e76af41ed0350183eed2addf16). It copies native files from the installed Body Tracking SDK tools directory and verifies 18 paths against the SHA-256 manifest. Allow several GB for these files. Existing files stay in place.

For offline setup, supply an Assets folder containing the original AzureKinectExamples and extOSC folders with their Unity metadata. Use the second argument if the SDK is in a different location.

~~~powershell
.\Tools\Setup.ps1 -AssetsSource "D:\Original\Assets" -SdkTools "C:\Program Files\Azure Kinect Body Tracking SDK\tools"
~~~

## Play

1. Add the project root in Unity Hub. Let Unity import the assets. Open [GesturalBoids.unity](../Assets/GesturalBoids/GesturalBoids.unity) and press Play.
2. Check the body and both hands in Setup. Press R to recenter after eight seconds. Tab enters the theater. Phone rotation through ZigSim is optional.
3. Raise the right hand above the chest for about a second. Move the light through the red birds. Keep facing the Kinect as the view turns.
4. Sit or kneel with both hands visible near the lap. H opens diagnostics and the option to remain standing. Once the screen turns white, wait for the cue and raise the left hand to restart.
5. Verify that the next round begins with twenty birds and the music continues. Space also starts or restarts the work. T toggles prompts. P enables a mouse preview for checking the scene without a live performance.

If tracking pauses, return to the sensor view and check both hands. If the sensor fails to start, check the SDK viewer, close other camera applications and rerun setup with Unity closed.

## Implementation

[Body tracking](../Assets/GesturalBoids/BoidBodyPose.cs) maps joints into stage space. The [early particle study](../Assets/GesturalBoids/GesturalBoidController.cs) uses separation, alignment and cohesion. The exhibited piece uses twenty persistent birds following moving targets, with shared responses to contact and a timed return. [Sound](../Assets/GesturalBoids/BoidSoundtrack.cs) alternates two recordings with an eight-second crossfade.

The work grew from my Kinect and OSC experiments. Third-party integrations and SDKs retain their own licenses. I used OpenAI Codex for implementation assistance, testing support and documentation.
