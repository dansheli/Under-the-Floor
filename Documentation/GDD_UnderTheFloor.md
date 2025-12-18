# Game Design Document: Under the Floor

## Version 1.0 | December 2025

---

## 1. Game Overview

### 1.1 Title
**Under the Floor**

### 1.2 Genre
- Exploration
- Puzzle
- Discovery
- Atmospheric Horror/Mystery

### 1.3 Platform
- PC (Windows)

### 1.4 Target Audience
- Players who enjoy exploration games
- Puzzle enthusiasts
- Fans of atmospheric narrative experiences
- Ages 13+

### 1.5 Game Summary
"Under the Floor" is a first-person exploration and discovery game where players explore an abandoned house and uncover its dark secrets by digging beneath the basement floor. As players dig deeper, they discover resources, upgrade their tools, and piece together a mysterious narrative through found items and environmental storytelling.

---

## 2. Core Mechanics

### 2.1 Exploration
- First-person navigation through a detailed house environment
- Interactive objects and environmental storytelling
- Discovery of hidden areas and secrets
- Atmospheric exploration with dynamic lighting

### 2.2 Digging Mechanic
The primary gameplay loop revolves around digging in the basement:

**Resources:**
| Resource | Depth | Rarity | Use |
|----------|-------|--------|-----|
| Dirt | 0-5m | Common | Basic crafting |
| Clay | 2-8m | Common | Construction |
| Coal | 5-15m | Uncommon | Fuel/Trading |
| Iron Ore | 10-25m | Uncommon | Tool upgrades |
| Copper | 15-30m | Rare | Electronics |
| Silver | 25-40m | Rare | Special items |
| Gold | 35-50m | Very Rare | Premium upgrades |
| Ancient Artifacts | 20-50m | Legendary | Story items |

**Digging Mechanics:**
- Grid-based digging system
- Different soil types require different tools
- Stamina system limits digging sessions
- Deeper layers reveal story elements

### 2.3 Tool Upgrade System

**Starting Tool:** Basic Shovel
- Dig Speed: 1x
- Durability: 50 uses
- Max Depth: 5 meters

**Upgrade Tiers:**

| Tier | Tool | Dig Speed | Durability | Max Depth | Required Materials |
|------|------|-----------|------------|-----------|-------------------|
| 1 | Basic Shovel | 1x | 50 | 5m | Starting |
| 2 | Iron Shovel | 1.5x | 100 | 15m | 10 Iron |
| 3 | Steel Pickaxe | 2x | 200 | 30m | 20 Iron, 5 Coal |
| 4 | Reinforced Drill | 3x | 500 | 50m | 30 Iron, 10 Copper |
| 5 | Ancient Excavator | 5x | Unlimited | 100m | Special Quest |

### 2.4 Inventory System
- Limited inventory slots (expandable)
- Resource stacking
- Quick-access toolbar
- Storage containers in the house

### 2.5 Story Discovery
- Found notes and documents
- Environmental clues
- Ancient artifacts with descriptions
- NPC dialogue and interactions
- Audio logs

---

## 3. Story and Narrative

### 3.1 Setting
The game takes place in a small, abandoned house on the outskirts of a forgotten town. The house belonged to a mysterious inventor who disappeared decades ago. Locals whisper about strange sounds coming from beneath the ground.

### 3.2 Plot Summary
The player inherits the house from a distant relative. Upon exploring, they discover a hidden basement behind a cracked wall. In the basement, they find old machinery and evidence of extensive underground excavation.

As the player digs deeper, they uncover:
- **Layer 1 (0-10m):** Personal items and diary entries revealing the inventor's early experiments
- **Layer 2 (10-25m):** Evidence of something being buried intentionally
- **Layer 3 (25-40m):** Ancient artifacts predating human civilization
- **Layer 4 (40-50m):** The truth about what lies beneath

### 3.3 Key Story Elements
1. **The Inventor's Journal** - Scattered pages revealing obsession with "what's below"
2. **Strange Machinery** - Devices of unknown purpose found throughout
3. **Ancient Warnings** - Inscriptions in unknown languages
4. **The Secret** - What the inventor found and why they disappeared

### 3.4 NPCs
- **The Shopkeeper** - Sells tools and buys resources
- **The Historian** - Provides lore and artifact analysis
- **The Mysterious Stranger** - Appears at key story moments

---

## 4. Game Flow

### 4.1 Game Start
1. Player arrives at the inherited house
2. Explore the house rooms
3. Discover the cracked wall in the corner
4. Break through to reveal basement stairs
5. Descend into the basement
6. Find the first shovel and begin digging

### 4.2 Gameplay Loop
```
Explore House → Dig in Basement → Collect Resources →
Upgrade Tools → Dig Deeper → Discover Story → Repeat
```

### 4.3 Progression Milestones
- **Milestone 1:** Break through basement wall
- **Milestone 2:** Reach 10m depth, first story revelation
- **Milestone 3:** Upgrade to Iron Shovel
- **Milestone 4:** Reach 25m depth, ancient discovery
- **Milestone 5:** Unlock the Ancient Excavator
- **Milestone 6:** Reach 50m depth, final revelation

---

## 5. Visual Style

### 5.1 Art Direction
- Semi-realistic with stylized elements
- Muted color palette with warm interior lighting
- Contrast between cozy house and dark underground
- Particle effects for digging and discovery

### 5.2 Lighting
- Dynamic day/night cycle in house
- Lantern-based lighting in basement
- Bioluminescent elements in deeper layers
- Atmospheric fog and dust particles

---

## 6. Audio Design

### 6.1 Sound Effects
- **Digging:** Multiple sounds for different materials
- **Footsteps:** Surface-specific footstep sounds
- **Ambient:** Creaking house, wind, underground echoes
- **UI:** Satisfying clicks and inventory sounds
- **Discovery:** Musical stings for finding items

### 6.2 Music
- **House:** Melancholic piano, peaceful ambiance
- **Basement:** Tense, mysterious undertones
- **Deep Underground:** Otherworldly, ancient sounds
- **Discovery Moments:** Orchestral swells

---

## 7. User Interface

### 7.1 HUD Elements
- Health/Stamina bar
- Current tool display
- Quick inventory bar
- Depth meter (in basement)
- Mini-map (optional)

### 7.2 Menus
- Main Menu
- Inventory Screen
- Upgrade Workshop
- Journal/Story Log
- Settings
- Pause Menu

### 7.3 UI Style
- Clean, minimalist design
- Parchment/aged paper aesthetic
- Hand-drawn icons
- Readable fonts with character

---

## 8. Technical Specifications

### 8.1 Engine
- Unity 2022+ with Universal Render Pipeline (URP)

### 8.2 Target Performance
- 60 FPS on mid-range hardware
- 1080p minimum resolution
- 4GB RAM minimum

### 8.3 Save System
- Auto-save functionality
- Multiple save slots
- Cloud save support (future)

---

## 9. Development Phases

### Phase 1: Foundation (Current)
- [x] Project setup
- [ ] Basic house scene
- [ ] Basic basement scene
- [ ] First-person controller
- [ ] Basic UI framework

### Phase 2: Core Mechanics
- [ ] Digging system
- [ ] Resource collection
- [ ] Inventory system
- [ ] Tool system

### Phase 3: Progression
- [ ] Upgrade system
- [ ] Story items
- [ ] NPC interactions
- [ ] Save/Load system

### Phase 4: Polish
- [ ] Sound effects and music
- [ ] Visual effects
- [ ] Bug fixing
- [ ] Optimization

### Phase 5: Release
- [ ] Final testing
- [ ] Launch preparation
- [ ] Post-launch support

---

## 10. Agent Responsibilities

### Agent 1: Environment/Scene Builder
- Create house interior (living room, bedroom, kitchen)
- Design basement layout
- Implement lighting and atmosphere
- Create interactive environment elements

### Agent 2: Digging Mechanic
- Grid-based digging system
- Resource spawning logic
- Depth-based resource distribution
- Digging animations and feedback

### Agent 3: Upgrade System
- Tool upgrade interface
- Resource cost calculations
- Tool stat modifications
- Unlock progression

### Agent 4: Story and Narrative
- Write story content
- Create collectible items
- Design environmental storytelling
- Script NPC dialogue

### Agent 5: Audio and Sound Effects
- Source/create sound effects
- Implement audio system
- Design ambient soundscapes
- Compose or source music

### Agent 6: UI/UX Designer
- Design all UI screens
- Implement HUD elements
- Create inventory system UI
- Ensure accessibility

### Agent 7: NPC/Interaction System
- Design NPC behaviors
- Implement dialogue system
- Create interaction triggers
- Set up quest/task system

### Agent 8: Asset Organization
- Maintain folder structure
- Organize imported assets
- Document asset usage
- Manage dependencies

### Agent 9: Game Director
- Oversee all development
- Ensure GDD compliance
- Coordinate between agents
- Make design decisions

### Agent 10: Code Reviewer
- Review all scripts
- Ensure code quality
- Test for bugs
- Optimize performance

---

## Appendix A: Controls

| Action | Keyboard | Mouse |
|--------|----------|-------|
| Move | WASD | - |
| Look | - | Mouse Move |
| Interact | E | Left Click |
| Dig | - | Left Click (with tool) |
| Inventory | Tab/I | - |
| Pause | Escape | - |
| Sprint | Shift | - |
| Crouch | Ctrl | - |

---

## Appendix B: File Structure

```
Assets/
├── Scenes/
│   ├── MainMenu.unity
│   ├── HouseScene.unity
│   └── BasementScene.unity
├── Scripts/
│   ├── Player/
│   ├── Digging/
│   ├── Inventory/
│   ├── UI/
│   ├── NPC/
│   └── Managers/
├── Prefabs/
│   ├── Player/
│   ├── Environment/
│   ├── Items/
│   └── UI/
├── Materials/
├── Textures/
├── Models/
├── Audio/
│   ├── SFX/
│   └── Music/
└── UI/
    ├── Sprites/
    └── Fonts/
```

---

*Document created for "Under the Floor" development team*
*Last updated: December 2025*
