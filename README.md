# In the beginning

An interactive installation by Efrem A.  
Original music by Efrem A. & Gabriel G.

[![A figure surrounded by white birds on a curtained stage](Media/Stills/Opening.jpg)](https://github.com/efremx/In-the-beginning/raw/refs/heads/main/Media/In-the-beginning.mp4)

[Watch the film (3:19)](https://github.com/efremx/In-the-beginning/raw/refs/heads/main/Media/In-the-beginning.mp4) · [Read the report](Report/In-the-beginning.pdf) · [Run the installation](Documentation/Setup.md)

Twenty birds circle a figure on a stage. When you raise your hand, five of them become a sword of light. The others turn against you.

I’ve always been fascinated by the moment Adam and Eve become aware of themselves. Before they leave the garden, they begin to hide. What has changed is how it feels to be seen.

In this work, the theater lets you watch yourself from a place you could never stand. As the camera moves behind you, a shadow on the curtain finishes a gesture you’ve already made. The birds lie at your feet. To bring them back, you have to sit with them.

## Stills

![White light in the hand as the flock turns red](Media/Stills/Confrontation.jpg)

![A shadow still reaching as the participant lowers their arm](Media/Stills/Shadow.jpg)

![The white birds return above the seated figure](Media/Stills/Stillness.jpg)

![The last birds merge with the brightening figure](Media/Stills/Return.jpg)

## The installation

An Azure Kinect follows the participant’s body in real time. The [flock](Assets/GesturalBoids/BirdRestorationEncounter.cs) moves around the chest and reacts to each gesture. The [stage](Assets/GesturalBoids/BoidPresentationStage.cs) holds a short history of the same movements so the figure and its shadow can fall out of step.

Made in Unity for one participant. Live tracking requires the [separate Kinect integration and SDKs](Documentation/Setup.md). The film and report can be viewed without a sensor.
