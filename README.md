<div align="center">

# Stories in Stock

**A corner store where every customer has a story, and you have to move to hear it.**

A story game for older adults, made by four students at NTUT.

Last update, Dec 25 2026

[Trailer](#trailer) · [Gameplay](#gameplay) · [Customers](#the-customers) · [How to play](#how-to-play) · [Run it](#run-it-yourself) · [Credits](#credits)

</div>

## Trailer

<div align="center">
<a href="docs/trailer.mp4"><img src="docs/trailer.gif" width="300" alt="Moments from the trailer. Select to watch it with sound."></a>

**[▶ Watch the trailer with sound](docs/trailer.mp4)** (1 min 8 s)
</div>

## Gameplay

<div align="center">
<a href="docs/gameplay.mp4"><img src="docs/gameplay.gif" width="640" alt="A fast run through the gameplay demo. Select to watch it with sound."></a>

**[▶ Watch the gameplay demo with sound](docs/gameplay.mp4)** (1 min 57 s)
</div>

## What it is

You take over a small corner store. People come in for bait, cat food or a phone call, and each of them carries a story. To unlock it, you help them: reach up, cast a fishing line, walk a cat home, remember a phone number.

AI storytelling has quickly reached older people. We wanted to answer it with stories written by people, and with small challenges that give a reason to move, remember and talk to each other. The characters lead the way, so nobody has to feel like a burden for joining in.

<div align="center">
<img src="docs/shot_store.jpg" width="130" alt="The storefront, with Miss Cathy waiting at the counter">
<img src="docs/shot_inside.jpg" width="130" alt="Uncle Chen playing his erhu outside, seen from inside the shop">
<img src="docs/shot_bully.jpg" width="130" alt="Uncle Chen holding on to his erhu">
<img src="docs/shot_choice.jpg" width="130" alt="Choosing who to call for help">
<img src="docs/shot_dial.jpg" width="130" alt="Dialling a phone number from memory">
<img src="docs/shot_cars.jpg" width="130" alt="Six black cars arriving">
</div>

## The customers

| | Their story | What you do |
|---|---|---|
| **Uncle Chen** | Plays the erhu outside the store. Everyone thinks he is poor. | Give and take, remember phone numbers, make the call |
| **Austin** | A foreigner who buys bait every morning at six. | Cast, wait and pull in a fish, then prepare it |
| **Miss Cathy and Snow** | She bought cat food every day. Then one day, she didn't come. | Hold Snow steady, walk her home on a map, search for her |
| **Mr. Lin** | An old soldier with a list in someone else's handwriting. | Find the items on his list and pack his bag |

Your choices change what happens next, and some paths only open after an earlier choice. Each finished story leaves a photo in your album.

## How to play

The phone is your hand. Most movements also have a button, for anyone who prefers to tap.

| Movement | In the game |
|---|---|
| Push forward or reach out | Give something, or take it |
| Stretch out, then pull back | Cast the line and bring in the fish |
| Swing down and lift up | Prepare the fish |
| Hold still | Let Snow settle in your arms |
| Move in a circle | Pack Mr. Lin's bag |
| Walk, or step on the spot | Follow the map with Snow |

**Made to be comfortable:** voices with large subtitles, bigger text (`A+`), 1x and 1.5x speed, voiced tutorials, and hints instead of game overs.

## Run it yourself

You need **Unity 6000.6.5f1** with Android Build Support, and [Git LFS](https://git-lfs.com) for the art and sound.

```bash
git lfs install
git clone https://github.com/pollrecords/STY_ON_STCK.git
```

1. Open the folder in Unity and open `Assets/Scenes/StoryInStock.unity`.
2. Press **Play**.
3. To play on an Android phone (Android 8 or newer), connect it by USB and choose **Story in Stock > Phone > Install on Android phone**.

Miss Cathy's walks use the phone's location to draw the streets around you. Map data is loaded from the internet.

<details>
<summary><b>Where things are</b></summary>

| Folder | What is inside |
|---|---|
| `Assets/Resources/Story/chapter1.txt` | The whole story: lines, choices, camera and mini games |
| `Assets/Stage` | Characters and backgrounds |
| `Assets/Resources/VO` | Voices, one folder per character |
| `Assets/Scripts/StoryInStock` | The game's code |
| `docs` | Pictures and videos for this page |

</details>

## How we used AI

We believe AI is a tool, not a replacement, and we use it to learn and grow as developers and technologists.

- **Made by people:** the story, the characters, the watercolour art and the animation.
- **Made with help from AI:** About 70% of the code, because of our short schedule, our limited experience, high ambitions and the character voices, which are computer-generated. Had fun using unity for the first time and understanding the code, pipeline and camara play.

## Credits

Made by four students at NTUT (National Taipei University of Technology).

- **Voices:** [Chatterbox](https://github.com/resemble-ai/chatterbox) (MIT), [Kokoro](https://huggingface.co/hexgrad/Kokoro-82M) (Apache 2.0) and [Piper](https://github.com/rhasspy/piper) (MIT)
- **Maps:** © [OpenStreetMap](https://www.openstreetmap.org/copyright) contributors, [OpenMapTiles](https://openmaptiles.org), [OpenFreeMap](https://openfreemap.org)
- **Icons:** [Arrows icons created by BizzBox - Flaticon](https://www.flaticon.com/free-icons/arrows)
- **Voice research:** pinggy.io, localaimaster.com, aivideosensei.com
