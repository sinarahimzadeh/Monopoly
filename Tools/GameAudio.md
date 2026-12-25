# Game audio

GameAudio installs persistent local playback and a Sound button automatically. Music and effects each default to 50%. The sliders range from 0% to 100%. Mute All preserves both slider values. Preferences persist between scenes and launches.

The runtime loads these Unity AudioClip resource paths.

- `Assets/_Ropoly/Resources/Audio/BoardMusic.wav`
- `Assets/_Ropoly/Resources/Audio/DiceRoll.wav`
- `Assets/_Ropoly/Resources/Audio/TokenStep.wav`

Audio assets are currently missing. Sound generated the clips, but its local download helper failed to save the WAV files and continuation files, including after recovering the download links. Playback skips missing clips. The controls and animation hooks are implemented, but audible playback remains incomplete.

The intended music is a quiet original instrumental with electric piano, upright bass, light brushed percussion and pads at 82 BPM. The effects are two dice settling on a felt tabletop and one soft wooden token tap. No substitute audio was generated.
