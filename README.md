# 🚗 Blindrider

## 📖 Project Overview
Blindrider is a **3D asymmetric co-op driving game** built with Unity. Three players share one car, but each lives with a different limitation: the **Blind Driver** sees only glowing depth contours, the **Deaf Passenger** hears nothing, and the **Mute Backseat** cannot speak. The goal is to **navigate the city together and park the car in the target zone** — no single player can do it alone, so gestures and voice are your only lifelines.

**The communication chain:** Mute Backseat → *hand signals* → Deaf Passenger → *voice* → Blind Driver.

## 🎮 How to Play (Download & Run)
You can download and play the latest Windows build of the game via our GitHub Release:

👉 **[Download Blindrider Demo Here](https://github.com/longkimneng-code/Blindrider/releases/tag/Demo)**

**Instructions:**
1. Click the link above and download `Blindrider.zip` from the Assets section.
2. **Extract** the ZIP file to a folder on your computer.
3. Double-click `Blindrider.exe` to launch the game.
4. **You need exactly 3 players.** Run three copies on one PC, or share the extracted folder with two friends on the same Wi-Fi / LAN.
5. One player clicks **HOST**; the other two click **JOIN** and enter the host's IPv4 address (use `127.0.0.1` if all copies run on the same PC).
6. Each player chooses a **different role**, then everyone clicks **READY**.
7. At **3 / 3 READY** the ride starts. Reach the parking zone and hold still for 1.5 seconds to win! 🏁

## 🕹️ Controls
* **W / Up Arrow**: Move Forward *(Blind Driver)*
* **S / Down Arrow**: Brake / Reverse *(Blind Driver)*
* **A / Left Arrow**: Move Left *(Blind Driver)*
* **D / Right Arrow**: Move Right *(Blind Driver)*
* **Mouse**: Look around *(all roles)*
* **Tab (hold)**: Look back at the backseat *(Deaf Passenger)*
* **1 – 6**: Gestures — Left / Straight / Right / Stop / Reverse / Park *(Mute Backseat)*
* **0**: Clear gesture *(Mute Backseat)*
* **Esc**: Pause menu / leave ride
* **Microphone**: Always on during the ride — no push-to-talk. Headsets recommended. *(Mute Backseat cannot speak; Deaf Passenger cannot hear.)*

## 👥 Team Members
* Kol Udom
* Long Kimneng
* Rat Daro
* Nob Johnson

## 🛠️ Built With
* Unity Engine (Unity 6.3 LTS, Universal Render Pipeline)
* C#
* Mirror Networking (KCP / UDP) for the 3-player lobby and host-authoritative car physics
* Unity Input System & TextMeshPro
* Blender (for 3D assets)
* Mixamo (character rigs & animations)

## 🌐 Network Notes
* Host listens on **UDP port 7777** — allow the game through Windows Firewall (Private networks).
* Joining requires the host's **IPv4 address** (`ipconfig` on Windows), not `localhost`.
* If joins fail on campus/office Wi-Fi, try a phone hotspot (some routers isolate devices).
