# Running In the beginning

Use Windows, Unity 6000.2.13f1 with the Built-in Render Pipeline, Git for Windows, an Azure Kinect DK and a compatible GPU. Install Azure Kinect Sensor SDK 1.4.1 and Body Tracking SDK 1.1.2. Verify body tracking in the SDK viewer, then close it before launching Unity.

## Prepare the project

Download or clone this repository. The [Azure Kinect Examples integration by RF Solutions](https://rfilkov.com/product/azure-kinect-examples-unity/) is a separate paid Unity asset. Use your licensed copy. The Microsoft SDKs alone do not supply these Unity scripts.

1. Import the integration into a Unity project or use an extracted copy with its Unity metadata. Locate the folder containing AzureKinectExamples and AzureKinectExamples.meta. The required subfolders are KinectScripts, Resources and SDK.
2. Close Unity. Run the following from this repository's root in PowerShell, substituting that folder's path.

~~~powershell
.\Tools\Setup.ps1 -AssetsSource "D:\UnityIntegrations\Assets"
~~~

If the integration is already in this project's Assets folder, run the script without arguments. Use -SdkTools to specify a custom SDK tools folder.

The script works offline. It copies the integration, checks the two scene script identifiers, then copies and verifies 18 native runtime paths against the presentation station's SHA-256 manifest. Allow several GB. Existing files stay in place. The private Unity integration and local runtime files are ignored by Git.

## Optional phone input

The installation uses Kinect alone by default. For ZigSim, set BoidPhoneInput to ZigSimJson before pressing Play, enable phone orientation on the controller and send JSON over UDP to the computer on port 7777. JSON needs no OSC library.

For ZigSim's binary OSC format, install [extOSC](https://github.com/Iam1337/extOSC), enable the EXTOSC scripting define for the target platform and select OSC on BoidPhoneInput. Keep the define off when the library is absent.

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
