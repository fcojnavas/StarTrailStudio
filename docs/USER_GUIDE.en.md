# StarTrail Studio — User guide

**Version 0.1.0**

With StarTrail Studio, you can combine a night's photos into a star-trail image or turn them into a timelapse. You can also remove aircraft and satellite passes, correct small camera shifts and improve the sky. Everything is processed on your computer; the originals stay as they are.

## 1. Installation, updates and removal

StarTrail Studio runs on 64-bit Windows 11. The installer includes .NET, and you can work offline as long as your photographs are on an accessible drive.

For your first attempt, try a few photos before loading a whole night's shooting. Allow room for the results: a sequence of hundreds of TIFF files takes considerably more space than an MP4.

### Install the app and open the guide

1. Run **StarTrailStudio-0.1.0-Setup.exe**.
2. Choose Spanish or English and accept the Windows permission prompt.
3. Choose an installation folder. You can also create a desktop shortcut and register **.stproj** projects in **Open with**. Registration does not replace a default app you already chose in Windows.

Open the guide from the Start menu, **Help → Open user guide**, or **F1**. The app opens the interface language; the Start menu opens the language chosen during installation. You can read it offline and print the current page or save it as PDF in your browser. When copying it to another computer, take the whole folder so images and links still work.

- **Update:** keep a copy of your projects, close StarTrail Studio and run the new installer in the same location.
- **Uninstall:** use **Windows Settings → Apps → Installed apps**. Your photos, projects, exports and personal data are kept.

Before loading a whole night's photographs, consider their resolution and the effects you plan to use: both influence memory requirements. Start with 16 GB of RAM; 32 GB provides more headroom for roughly 46 MP photographs. You will also need free disk space for outputs, sequences and temporary files, so there is no single photograph count that can be guaranteed for every computer.

## 2. Your first stack

If you are unsure which settings you need, make a stack with effects off first. It will show you what needs attention. Then change one thing at a time so you can tell whether it helped.

### Your first image, step by step

#### Prepare your sequence

Prepare consecutive photographs with the same framing. Use Nikon NEF, Fujifilm RAF, Sony ARW/SRF/SR2 and Canon CRW/CR2/CR3 directly, or JPG, PNG and TIFF, keeping consistent dimensions and adjustments.

![Individual photograph · Original sample](manual-assets/example-frame.jpg)

#### Add photographs

Use **Add images**, **Add folder**, or drag files/folders into **Frames**.

![Add images or Add folder.](manual-assets/import-frames.en.jpg)

#### Review the selection

Inspect the photographs and uncheck those you want to exclude. All included images must have matching dimensions.

![Inspect photographs and uncheck those you want to exclude.](manual-assets/import-frames.en.jpg)

#### Stack with effects off

Select **Trails**, leave effects off and click **Stack** for an initial **Lighten** reference result.

![Lighten result. Select Final image to inspect the stack.](manual-assets/stack-result.en.jpg)

#### Export the image

Click **Export**, choose the destination, name and format, then save the image.

![Export saves a separate image.](manual-assets/export.en.jpg)

#### Save the project

Use **File → Save** to retain source references, selections and settings in a `.stproj` project.

![File → Save keeps the project.](manual-assets/file-menu.en.jpg)

> **Originals kept safe**
>
> When you finish, keep both the exported image and the project. The image is ready to share, while the project lets you continue working with every completed stack version at original resolution and precision, together with its settings. Keep the original photographs too, since they remain external files.

### Where should I start?

| I want… | Start with… | Check… |
| --- | --- | --- |
| A still image of stellar arcs | **Trails**, **Sky** on **Lighten**, effects off | Trail continuity and passing lights. |
| Arcs over a cleaner landscape | **Sky** on **Lighten** and **Ground** on **Mean with rejection** | Horizon mask and landscape detail. |
| Arcs over my favorite landscape photograph | **Sky** on **Lighten** and **Ground** on **No stacking · reference photo** | Reference name before **Stack**. |
| Stars with bright heads and soft tails | **Comet mode** after a reference stack | Apparent length and fading direction. |
| A film with natural motion | **Timelapse** in **Normal** mode | Order, duration, framing and flicker. |
| A film with growing or moving trails | **Timelapse** in **Accumulative** or **Moving trails** | Growth or expiration of older contributions. |
| To develop one photograph | Include one original, adjust it and Export | That an older **Final image** version is not selected. |

## 3. Workspace, language and theme

The window has three areas: photographs on the left, the viewer in the middle and tools on the right. The bottom bar tells you what the app is doing and lets you cancel an operation.

Choose between two kinds of work:

- **Trails** combines the stars' paths into a photograph.
- **Timelapse** turns the photos into a movie. You can show stars moving or animate their growing trails.

Both modules use the same included photos and cleanup decisions. Reconstruction and light pollution settings are separate; the reconstruction sky mask is shared.

In the photo list, a **checkbox** decides whether a photograph contributes to processing. Clicking its **row** chooses what you view and edit. Before developing, also check whether you have selected an original or a **Final image**.

### Find your way around the window

Think of the window as a path from left to right: choose your material in **Frames**, examine the image or video in the center, and decide how to process it with the tools on the right. Drag the vertical dividers to give more room to the list, viewer or settings.

At the top are the menus, project name and a toolbar with shortcuts for adding images or folders, viewing controls, and the **Trails** and **Timelapse** buttons. The active module is highlighted. Switching modules lets you use the same originals for a different kind of output; it does not start another project or discard completed stacks.

| Area | What you will use it for | What changes between modules |
| --- | --- | --- |
| **Frames**, on the left | Review originals, choose which enter processing and retrieve completed versions | The list is shared. Choosing a row does not choose the playback position. |
| Viewer, in the center | Examine a photo, stack, mask or video preview | Trails provides photographic inspection; Timelapse adds playback and navigation through output frames. |
| Tools, on the right | Prepare settings for the active module | Trails organizes development and stacking for an image; Timelapse organizes the sequence, animation and video output. |
| Bottom bar | Follow the current operation, read progress and cancel | The message describes processing even if you are browsing another photograph. |

### Frames: originals, selection and results

**Frames** lists imported photographs with a name and inclusion checkbox. Its header shows the number of originals and a summary of their dimensions, with a warning if included photographs have incompatible sizes. After trail detection, rows also show the **↗** count and badges by type. These figures help locate photographs needing review; they are not the output video frame count.

Click an original's name to make it the active photo. In Trails it loads in the viewer and its development settings appear on the right; Trail cleaning also shows its candidates. The checkbox works independently, so you can inspect an unchecked photograph without including it in processing again.

Each completed stack adds a row at the end named **Final image 1**, **Final image 2**, and so on. These rows have no checkbox because they are results, not new sequence inputs. Select one to view that version, adjust its own development or export it. Changing stacking options afterward leaves that version intact until you create another with **Stack**.

For example, leave all originals included, select one to review an aircraft trail, then choose **Final image 1** to assess the combined result. You do not need to uncheck the other photographs to change what you are viewing. The [import chapter](manual-pages/import.en.html) explains adding or removing entries and working with multiple rows.

### Understand what the viewer is showing

The viewer does not always show the result of the settings you have just chosen. Before interpreting the image, check the active module and where the view comes from:

| Situation | What you are seeing | How to update or inspect it |
| --- | --- | --- |
| An original selected in Trails | The active photo with its development and any enabled cleanup viewing options | Choose another row to inspect another shot. Hide masks to assess the photograph. |
| A stack in progress | A progress view once processing reaches frame combination | Wait for completion before judging the new version. |
| A selected **Final image** | That version's stored result with its output development | To apply other methods or effects, stack again and select the new version. |
| Mask editing | The reference photograph with the selection overlaid and editing tools available | Refine the selection and apply or discard it before continuing with the adjustment. |
| Timelapse before preview generation | The available reference image, which may be an original or a Trails result | Click **Preview** to calculate the animation. An image in the center does not mean a video preview has been generated. |
| Timelapse with a generated preview | The output frame at the current preview position | Use playback, step buttons or the position bar; regenerate after changing settings. |

Once a Timelapse preview exists, clicking another original changes the active photo for per-photo controls but does not replace the displayed video frame with that original. Return to **Trails** to inspect it as a photograph. This lets you review the video while keeping input selection separate from playback position.

In Trails, the top zoom controls help inspect the photograph and its masks; the [viewer guide](manual-pages/viewer.en.html) explains viewing at 100% and panning. The Timelapse preview fits the available space and is inspected with its playback controls. Changing photographic zoom or viewer background brightness does not alter exported framing or brightness.

### The Trails tools

The right panel in Trails brings together the tools for preparing a star-trail photograph. Collapse sections to leave only the ones you need in view. They appear in this order:

| Section | What it does | What to check before using it |
| --- | --- | --- |
| **RGB histogram** | Shows how light, shadow and color are distributed in the displayed image | Hide masks when assessing the photograph. |
| **Develop · Basic** | Adjusts light, color and detail for **Whole image**, **Sky** or **Ground** | Check whether an original or a **Final image** is selected: each has its own development. |
| **Stacking** | Chooses sky and ground methods, mask and reference, plus alignment, crop, order and cumulative saving | These values prepare the next stack without replacing a completed version. |
| **Sky noise reduction** | Combines neighbors with stars aligned before trails are formed | It needs a reviewed mask and is a Trails feature. |
| **Light pollution** | Corrects sky background and color cast in the active original | Check the photo and link state before sharing values and mask with included photos. |
| **Trail gap filling** | Chooses how to bridge discontinuities and compares reconstructed areas | Assess a version without filling first to distinguish observations from additions. |
| **Comet mode** | Shapes trails through fading | **Sky** must use **Lighten**. |
| **Trail cleaning** | Detects candidates, chooses corrections and reviews the active photograph before applying cleanup | Detection, displaying masks and applying correction are separate choices. |

**Stack**, **Export** and **Cancel** stay at the foot of the panel, outside the scrolling settings area. **Stack** calculates another version from included originals; **Export** saves the selected version when a **Final image** is active. If you are preparing a new result from originals, check the [export workflow](manual-pages/export.en.html) to understand what will be calculated.

Some adjustments, such as development of the active image, become visible immediately. Others, such as the stacking method or comet, need **Stack**. If an effect appears to make no difference, first check whether you are viewing an earlier completed version.

### The Timelapse tools

Switching to Timelapse reorganizes the right panel around the video you want to produce. You do not have to stack a Trails image first: video is calculated from included originals and your chosen range.

| Section | What you choose here | When to use it |
| --- | --- | --- |
| **Sequence and animation** | Normal, Accumulative or Moving trails; first and last shot, step, order and animation timings | Decide which part of the night to show and how trails build. Growth, intro and hold timings are enabled according to mode. |
| **Format and framing** | FPS, resolution and fixed crop | Prepare duration and output format without changing originals. |
| **Trails and reconstruction** | Moving window, comet, mask, improved stacking and filling | Use with modes that combine photographs; these tools do not form arcs in Normal. |
| **Exposure and flicker** | Video exposure, photo development, flicker reduction and light pollution | Adjust appearance and continuity of brightness across the sequence. |

Below the image are the frame count and duration summary, preview freshness status, and controls to return to the beginning, step back, play or pause, and step forward. **Frame (from 0)** selects a particular position. **Start**, **25 %**, **50 %**, **75 %** and **End** navigate growth checkpoints; play or browse the whole sequence to inspect the intro and hold as well.

At the foot of the right panel are **Preview**, **Export MP4…** and **Export sequence…**, with an image format selector for the sequence. A preview lets you try settings but does not save the finished video. You can also export directly without previewing first. Find complete examples in the [sequence and animation guide](manual-pages/timelapse-sequence.en.html).

### What is shared when you switch modules

Included photographs and cleanup decisions for aircraft, satellites, meteors and stars are shared. To change which candidate is corrected in a video, return to **Trails → Trail cleaning**, review the selection and regenerate Timelapse afterward.

Each module has separate stacking, filling, comet and light pollution settings. The common sky mask delimits stacking and reconstruction effects; per-photo development and pollution masks have their own purposes. Original-photo development enters Timelapse only if you enable **Apply photo development**, and **Final image** development does not become a video adjustment.

Follow the same path as you work: select what you want to inspect, adjust the appropriate tool, then update the result with **Stack** or **Preview** when needed. Finally, export the output and save the project to retain your decisions.

### What each menu contains

- **File:** projects, import and export. **Exit** closes the app with the same unsaved-changes confirmation as the window's close button.
- **Edit:** **Undo** steps back through project changes or the mask you are editing.
- **Process:** separates actions into two submenus. **Trails** offers trail detection and **Stack**; **Timelapse** offers **Generate preview**, **Export MP4…** and **Export sequence** as PNG, JPEG or TIFF. Only actions for the active module that can run with the current photos and settings are available; MP4 requires 1080p or 4K. **Cancel** stops the current process. **F5** stacks in Trails or generates the preview in Timelapse.
- **View:** switch between **Trails** and **Timelapse** under **Module**, change magnification under **Zoom**, or choose theme and language. Zoom is enabled when an image is displayed.
- **Help:** **Open user guide**, also available with **F1**, and **About…** for version and author. The guide opens directly in the interface language.

### Language, theme and tool status

The **status dot** next to a tool helps you see whether its settings are in use:

- The accent color means the configuration is active.
- Gray means settings have changed but their application is off.

Hover over it for more information. Collapsing a section only hides its controls; its effects can remain active.

If a tool is disabled during processing, wait for the operation to finish or stop it from the bottom bar or **Process → Cancel**. The same bar shows the elapsed time.

You can choose light, dark or system appearance under **View → Theme**, and Spanish or English under **View → Language**. The app starts in Spanish with the dark theme; these visual preferences are not saved in projects.

A new project appears as **Untitled project** or **Proyecto sin título** until you save it, when it takes the file's name. Open **Help → About…** to find the application description, version and author.

## 4. Importing and selecting photographs

A sequence is a set of photographs processed together. For regular trails, use consecutive photos of the same size and keep the framing consistent.

Before stacking:

1. Add the full sequence with **Add images**, **Add folder**, or by dragging it into **Frames**.
2. Look at a few photos near the beginning and end. If you imported several batches, check the joins too.
3. Uncheck shaken photos or lighting you do not want to accumulate. Compare before removing them: excluding a photo can also leave a gap in a stellar trail.

You can keep a landscape photo without adding it to the trails. Later, choose it as a reference with **No stacking**.

### Select, include and work with multiple rows

The list holds two independent choices: which photo is active and which photos participate in processing. Keeping them separate is especially useful when reviewing a long sequence:

| Action in Frames | What you choose | Example use |
| --- | --- | --- |
| Click a row | The active photo or version to inspect | Examine an original with an aircraft trail or return to a completed stack. |
| Check or uncheck its box | Whether that original enters subsequent calculations | Leave out a shaken shot while keeping it in the project. |
| <kbd>Ctrl</kbd> + click several rows | A selection of separate rows | Choose several entries to remove through the context menu. |
| <kbd>Shift</kbd> + click | A selection of consecutive rows | Select part of the list without choosing every photograph individually. |

When you select several originals, the last added to the selection becomes active for per-photo controls. Other highlighted rows remain selected, but they do not restrict stacking to that group: processing uses originals with their inclusion boxes checked. A single click returns you to one selected row.

The **Develop** or **Light pollution** link also does not use highlighting as its destination list. It shares the active original's settings with other originals included through their checkboxes. Review those boxes before enabling the link, even if only one row is highlighted. **Final images** stay outside this synchronization.

In Timelapse, inclusion boxes are only the first selection. Range, frame step and, where applicable, endpoints reserved for cleanup references are applied afterward. This is why the original count in Frames can differ from the video's output count.

### Formats, order and photo selection

You can import several files at once in JPG/JPEG, PNG, TIFF/TIF, Nikon NEF, Fujifilm RAF, Sony ARW/SRF/SR2 and Canon CRW/CR2/CR3. For Sony and Canon, compatibility depends on the camera and encoding supported by the bundled LibRaw version. Convert other RAW formats, HEIC and XISF to a supported format first.

Import skips paths already added and sorts each batch by name/path. Later batches are appended, so importing a whole sequence together with zero-padded names helps preserve chronological order. This matters because the list does not support rearranging photographs by dragging them.

**Uncheck** a photo to leave it out of processing while keeping it in the project. To remove its project reference:

1. Select one or more rows with <kbd>Ctrl</kbd> or <kbd>Shift</kbd>.
2. Right-click and choose **Remove from stack**.
3. Stack again for a result using the new list.

Neither removal nor unchecking deletes files from disk. Completed final versions are kept too. Import a removed photo again to restore its entry.

While import or detection finishes, you can continue browsing photos that have already loaded. Use this time to check for read errors or different image sizes. Photos that cannot be read will not be processed, and you will need to exclude incompatible dimensions because the app does not resize photographs for stacking.

During detection, the trail counters group candidates by type. Wait for temporal validation to finish before treating those figures as final.

When you are ready to work on another sequence, save the changes you want to keep and create a new project. If the current project contains photographs, the app asks for confirmation before clearing it.

## 5. Viewer and photographic information

Use the viewer to judge both composition and detail. Each scale answers a different question:

- With **Fit**, look at composition, the balance between sky and ground, and the length of the arcs.
- At **100%**, look for doubled stars, gaps, halos and aircraft remnants. Check branches and the horizon if you used a mask.
- Above 100%, a defect may be easier to locate, but enlarging the image adds no detail.

To compare versions, alternate between their rows and look at the same area at a similar scale. Hide masks when judging color. If a stack is still running, wait until it finishes before deciding whether you like the result.

### Separate viewing controls from output adjustments

Zooming in does not crop the export; it only lets you examine more detail. Likewise, viewer background brightness changes the area around the photograph rather than its exposure. To change output framing or brightness, use the appropriate crop or development tools.

Colored masks are another review aid. Hide them to inspect a correction without an overlay, but remember that hiding a mask does not disable the effect using its selection. To decide whether a trail is removed, change its checkbox and **Apply correction to stacking and export**; to change where a sky adjustment acts, edit its mask.

While editing a selection, the toolbar above the image provides drawing tools and actions to apply or discard changes. You are defining an area at this point, so finish that edit before continuing to adjust the photograph. The overlay color identifies the selection and will not appear as a cast in the exported file.

### Review a photograph and review a video

Use **Trails** to inspect small defects: select an original or final version and zoom to 100%. A generated **Timelapse** preview is mainly for judging motion, pace, trail continuity and brightness changes. Choose its position with the controls below the image, rather than by selecting an original in Frames.

After changing a photograph or setting, a frame from the earlier calculation may remain visible. Check preview freshness and click **Preview** again before judging the change. A single paused image is also insufficient for assessing the video: inspect several positions and play the whole sequence.

### Zoom and capture data

Choose a scale with **Zoom in**, **Zoom out**, **100%** and **Fit** above the viewer or under **View → Zoom**. Zoom ranges from 1% to 800%, with 25-percentage-point steps.

You can also work directly on the image: click for actual size, drag to pan and double-click to fit. If you prefer the keyboard, focus the viewer and press <kbd>Enter</kbd> or <kbd>Space</kbd> to switch between those scales. Scrollbars help you move around an enlarged image, while the background brightness control changes only the viewer's backdrop, leaving the photograph untouched.

Zooming an individual photograph loads its original resolution. **Stacking** progress uses reduced previews; the completed result is available at full size. **Fit** does not enlarge small images beyond 100%.

The strip below the viewer shows capture date, exposure, ISO, aperture, focal length, available white balance and zoom. A dash means the file does not supply that value. A completed stack shows only zoom information, since it combines several photographs.

Color information distinguishes capture white balance from embedded development XMP. Temperature and tint are shown when the XMP supplies them; relative adjustments are not presented as Kelvin. For RAW, the development panel also explains whether temperature comes from the camera or has been estimated from capture white balance. This reading is limited to embedded information: external XMP sidecars are not read.

## 6. Basic development and RGB histogram

### Develop a photo or finish a stack

**Development** brings together adjustments to light, color and detail. You can use it at two stages:

- On **originals**, to prepare what enters the stack—for example, to match a color cast between photos. You will need to stack again afterward.
- On a **Final image**, to give that version the finish you like without repeating the calculation.

If a star was already clipped in the camera, lowering exposure will not bring back its lost color.

| Visual goal | What to try, in order | Signs of excess |
| --- | --- | --- |
| A less orange or green sky | Start from **As shot**; then temperature and tint, or the eyedropper on a genuinely neutral area | Stars and landscape acquire the opposite cast. A polluted sky background is not necessarily neutral. |
| Brighten a dark photograph | **Exposure**; then **Shadows** to open the landscape, or select **Ground** to limit the change | Clipped stars or very visible shadow noise. |
| Retain bright stars while recovering the horizon | Reduce **Highlights** and adjust **Whites** before increasing contrast | Dull stars or halos around lights. |
| A deep sky retaining faint stars | Adjust **Blacks** moderately; watch the histogram and detail at 100% | Abrupt black patches and lost faint signal. |
| Emphasize detail or reduce haze | **Texture** for fine detail, **Clarity** for local contrast, **Dehaze** for haze | Grain, hard edges and halos near the horizon. |
| More expressive color | Try **Vibrance** before raising **Saturation** substantially | Flat, unnatural or clipped colors. |
| A monochrome interpretation | Choose the **Monochrome** profile or **Black and white**, then adjust contrast and endpoints | Lost separation between sky and landscape. |

Try profiles before fine-tuning color because they change the starting appearance. **Auto tone** helps explore a proposal, especially on a dark image; review it and adjust manually. To return to known values, reset the active region and check the settings of the other two regions too.

### Brighten the ground without changing the sky

If the landscape needs light but the sky already looks right, select **Ground** and raise exposure or shadows there. For a different sky balance or contrast, select **Sky**. **Whole image** supplies the common adjustment: regional settings follow it, so a global change still affects both regions.

Inspect the mask before compensating for a selection error with sliders. A bright strip above trees usually calls for a selection or feathering correction rather than lowering the whole photograph's exposure. Use modest feathering on defined edges and enough transition to avoid an artificial seam.

### Use your adjustments on other photos

The **link** copies adjustments to checked photos and keeps later changes synchronized. To use it:

1. Prepare a photo that represents the series well.
2. Choose **Whole image**, **Sky** or **Ground**.
3. Check the destination photos and enable the link icon.
4. Look at another photo near the beginning and end to see how it turned out.
5. Disable linking before adjusting a photo on its own; otherwise the other photos change too.

A **preset** is a set of adjustments saved under a name. It lets you repeat a look in another project without moving every control again. It applies to the active region; review the mask if the framing differs. Choose its name and click **Apply**: selecting it in the list does not change the photo yet.

### Where to find the controls

**RGB histogram** and **Develop · Basic** are at the top of **Trails**. They start expanded; click their headers to collapse them. Hover over a region button to see its name. Each development row has a label, a slider and a value you can type directly.

In **Trails → Develop · Basic**, you can start with the profile and white balance, move on to exposure and tones, then finish with detail and color. The table “What each development control does” explains the available adjustments. Try **Auto tone** for an initial suggestion, or use **Reset development** to restore neutral values in the active region.

Hover over a control for help. The link icon sits beside **Whole image**, **Sky** and **Ground**; follow “Use your adjustments on other photos” when you want several shots to share the same development settings.

To manage presets in **Develop** or **Light pollution**:

- **Apply:** choose a name and click **Apply**.
- **Save:** click **Save settings as preset** and enter a name. If it already exists, confirm replacement.
- **Delete:** select a preset and click **Delete**. It leaves the library without changing the photos.

Presets are stored on this computer and can be used in other projects. **Develop** presets affect the active region and retain the destination's capture white balance. **Light pollution** presets save activation, strength, gain and transition, but not mask geometry. With a link active, values also reach the checked photos.

The **RGB histogram** is a graph of the distribution of light and dark tones, with red, green and blue channels overlaid. It helps you see whether too many values are gathering at black or white; clipping indicators flag those extremes. It samples the sRGB view, including visible masks: hide them to judge the photo.

To locate clipped pixels in the selected image, press and hold either of the two small boxes at the top of the histogram:

- **Left box — shadows:** marks pixels with any RGB channel at 0 in **blue**.
- **Right box — highlights:** marks pixels with any RGB channel at 255 in **red**.

The warning stays visible while you hold the mouse button down. Release it to restore the normal image and retain the zoom. These marks are a viewing aid: they do not change your photographs, development settings or exports. They are calculated from the sRGB preview, rather than the original sensor values.

You can try the controls without each movement applying another adjustment over the previous one. The project retains your chosen values and uses them for both **Trails** viewing and export. Developing a **Final image** reuses its linear stack, while changes to the originals require a new stack to take effect. **Timelapse** has a separate exposure adjustment.

To adjust white balance, start with **As shot** to retain the original balance, or choose Auto from the dropdown to have the app analyze the image. You can also measure an unclipped neutral patch with the picker. Both the picker and the **Auto tone** wand have icon buttons whose names appear on hover.

**Temperature** runs from 2000 to 25000 K on a blue–amber track. For RAW, its label explains the source: **Camera temp.** uses Kelvin stored by the camera, while Est. temp. is calculated from white balance coefficients and the color matrix. The tooltip shows the capture value. When reliable metadata is unavailable, or you are editing the final stack, **Relative temp.** uses 6500 K as its reference.

Opening or resetting a photo preserves its initial appearance, and Kelvin synchronization retains each destination photo's own reference. When comparing with another converter, judge the image rather than copying its numbers: StarTrail Studio has its own algorithms and profiles, so values do not match Lightroom Classic.

When you open a supported RAW, LibRaw reads the sensor data and applies camera white balance without automatic exposure. This is why the first decode can take several seconds and the neutral result may appear darker than the camera JPEG. Compatibility depends on the camera model and compression variant; prepare each stack with photographs of matching dimensions and orientation.

RAW and all other supported inputs use the high-precision linear engine. Viewing at 100% and exporting both use native resolution, and TIFF can retain 16 bits per channel for further editing. RAW export is unavailable.

![Develop detail: region selection, presets, profile and white balance for the active photo.](manual-assets/develop-detail.en.jpg)

### What each development control does

Select a photograph or **Final image**, then **Whole image**, **Sky** or **Ground**. Drag a slider or enter a value. Compare against neutral settings; **Reset development** affects only the active region.

| Control | How to use it |
| --- | --- |
| **Profile** | **Neutral** is a starting point; **Color** changes color interpretation and **Monochrome** provides a monochrome base. These are custom profiles rather than manufacturer profiles. |
| Black & white | Enable to remove color from the active region. |
| **White balance** | **As shot** retains the starting balance. **Daylight**, **Cloudy**, **Shade**, **Tungsten**, **Fluorescent** and **Flash** are presets. Auto estimates balance; **Custom** allows temperature and tint adjustments. |
| Picker | Click the icon and choose a gray or neutral area, avoiding clipped stars and colored lights. Click the neutral patch to select it and close the picker; <kbd>Escape</kbd> cancels. |
| **Temperature** and tint | **Temperature** adjusts blue–amber balance; tint adjusts green–magenta. The label identifies the Kelvin source; values do not automatically match other converters. |
| **Auto tone** | The wand suggests starting tone adjustments; review and edit them. |
| **Exposure** (−5 to +5 EV) | Changes overall brightness; avoid clipping bright stars. |
| **Contrast** | Increases or reduces tonal separation. |
| **Highlights** / **Shadows** | Adjusts bright and dark regions respectively. |
| **Whites** / **Blacks** | Adjusts tonal extremes; watch histogram clipping indicators. |
| **Texture** / **Clarity** | Changes fine detail or local contrast; strong settings can emphasize noise and halos. |
| **Dehaze** | Changes haze contrast; inspect the background and horizon. |
| **Vibrance** / **Saturation** | Changes color strength; **Vibrance** is more selective. This differs from cleaning or noise reduction strength. |

Tone, contrast, detail and color percentage controls allow −100 to +100. The histogram shows the sRGB preview: hide masks to assess the photograph. A clipping indicator reflects values at the preview extremes and does not replace inspection at 100%.

### Whole image, sky, ground and synchronization

Edit the selection in the main viewer. Enable **All photos** to apply the same mask to every original in the project, including unchecked photos. Leave it off to save the selection only for the active photo.

When framing or the horizon changes between shots, add **Detect per photo** to obtain an independent mask for each photograph. In that case, edits to the active photo are not copied, so review the proposals. These two checkboxes determine how masks are saved; the link separately synchronizes development values between checked photos.

Use the three development icon buttons to choose **Whole image**, **Sky** or **Ground**. The highlighted border marks where you are working, and hovering over a button shows its name.

Each photo keeps independent settings for all three regions. Whole-image development is applied first, then sky and ground are blended using the shared mask and its feathered inverse. If there is no mask yet, choosing a region opens the editor so you can prepare one.

The link copies only the active region's settings and keeps other regions and masks. While it stays on, **Reset** also reaches checked photos. **Develop** and **Light pollution** links start off when you open a project.

Editing or synchronizing originals changes what will enter the next stack, so stack again to see the result. Final-image development is applied after that calculation and can be adjusted without repeating it; final versions also stay outside photo synchronization. If framing changes, check the mask too, since it belongs to the sequence's reference framing.

## 7. Projects and recovery

The project is your StarTrail Studio working file. It stores your decisions—included photos, cleanup, masks and settings—and completed stacking versions. An exported image is the separate file you can share or open in another editor.

To resume your work later:

1. Save a **.stproj** after importing the photos.
2. Save again after a lengthy trail or mask review.
3. Keep the originals too. If you move the project to another computer, their paths must still be accessible.

A **final version** is a completed stack. You can view it again, develop that version or export it without recalculating. Trying different cleanup or stacking methods still requires the originals.

### Save, open and recover a project

Use **File → New** to start another project, **Open** to load a `.stproj` and **Save** to create or update the file. If you registered the extension during installation, you can also choose StarTrail Studio through **Open with**.

The project stores source paths, inclusion choices, reviewed detections, masks and settings for both modules. Because photographs are kept separately, moving or renaming them can break those references. Keeping their locations stable will make reopening easier; the app does not offer a tool to relink all missing files at once.

When you reopen a project, saved **Trails** versions are ready to view without restacking. Generate the video preview again when you need it.

As you work, an asterisk beside the name reminds you of unsaved changes. If you try to create or open another project, or close the application, you can **Save**, **Discard** or **Cancel**. Canceling the Save As dialog also leaves the current project open.

The **recovery copy** is an automatic save for resuming work after an unexpected shutdown. After a few seconds without changes, it is written to **%LOCALAPPDATA%\StarTrail Studio\Autosave\recovery.stproj**.

If recovery is offered at startup:

1. Accept it.
2. Check the recovered photos, masks and settings.
3. Save the project under your own name and location.

Recovery keeps settings, references and all completed **Trails** versions. It does not include originals or the video preview. The latest change may be missing, so keep saving during your work.

**Edit → Undo** or <span class="key-combination"><kbd>Ctrl</kbd> + <kbd>Z</kbd></span> steps back through project changes during the session. History is not stored in the project file. Review the result and process again when a change requires it.

## 8. Stacking and alignment

### One method for the sky, another for the ground

**Stacking** combines several photos into one. You choose what to keep from each: the brightest pixels, an average, the darkest pixels, or a region from one particular photo.

The sky moves between photos while the landscape usually stays still. You can therefore choose a method for each region: **Lighten** draws stellar arcs; **Mean with rejection** is often more useful for fixed ground. **Lighten** on the ground also retains passing headlights and torches.

| Intended result | Sky / Ground | How to refine it |
| --- | --- | --- |
| **Trails** and all landscape illumination | **Lighten** / **Lighten** | Exclude or clean lights you do not want to accumulate. |
| **Trails** over stable ground with less noise | **Lighten** / **Mean with rejection** | Inspect moving vegetation and persistent lights: rejection cannot remove everything. |
| **Trails** over one particular landscape exposure | **Lighten** / **No stacking · reference photo** | Select the original with your preferred ground and check its name before **Stack**. |
| Reduce occasional landscape illumination | **Lighten** / **Darken** | Check shadows: it can also choose excessively dark contributions. |
| Examine a background without emphasizing trails | **Mean with rejection** for **Sky** | Compare faint stars: movement can attenuate them. |
| Keep the sky from one photograph | **No stacking · reference photo** for **Sky** | That region forms no new arcs and receives no **Lighten** effects. |

![Stacking detail: separate Sky and Ground methods and access to the mask.](manual-assets/stacking-detail.en.jpg)

### Use the landscape from one photo

The **reference photo** supplies a region as it appears in that shot, without combining it with other photos. This is useful when one shot has your favorite landscape lighting.

1. **Develop** that original and select its row.
2. For **Ground**, choose **No stacking · reference photo**.
3. Check the name shown under **Reference photo**. Selecting another original before starting can change it.
4. Click **Stack**. The reference can be excluded from the stack; its checkbox does not decide whether it supplies this region.

### Correct camera movement and retain useful framing

Enable small-shift alignment if a small translation between photos duplicates the landscape. Compare against a version without alignment. **Crop to common area** removes borders covered by only some photos, at the cost of part of the framing. Landscape alignment and stellar noise-reduction alignment serve different purposes and need separate assessment.

For more continuous arcs, try **Reduce gaps between trails** after obtaining a sound baseline. For long pauses, examine reconstruction and capture timing; stronger effects cannot recover observations never made. Define a sky mask to protect the landscape: without a mask, classic comet and gap filling can affect the whole image.

### Try a change and keep the previous result

1. Make a first stack.
2. Change the method or effect you want to try and click **Stack** again.
3. Alternate between the two **Final images** to compare them.
4. Select your preferred version before **Export**.

Each version keeps its result. Changing options prepares the next stack without changing the one already selected.

### Result comparison

To make the difference easy to see, this example uses 41 synthetic photos processed by the app with identical development. In your photographs, the result will also depend on the sky and how you captured it.

<figure class="app-shot"><a class="zoom-image" href="manual-assets/result-ground.en.png" target="_blank" rel="noopener"><img src="manual-assets/result-ground.en.png" alt="Ground with Lighten, Mean with rejection, Darken and the first photo as reference. Sky remains on Lighten." loading="lazy"></a><figcaption><strong>Ground</strong> with <strong>Lighten</strong>, <strong>Mean with rejection</strong>, <strong>Darken</strong> and the first photo as reference. <strong>Sky</strong> remains on <strong>Lighten</strong>.</figcaption></figure>

### Methods, versions and stacking progress

**Trails** always uses the high-precision linear engine; no effect or quality option needs to be enabled. RAW and 16-bit TIFF data retain their precision during processing. An 8-bit JPEG cannot regain information it never contained, but subsequent operations avoid intermediate 8-bit rounding. Detection may use 8-bit views to locate trails; stacking retains the linear photo samples. Comet fading and gap filling operate in linear light.

**Lighten** retains bright contributions to build star trails. Click **Stack** after changing frames, selection or effects. Each completed stack adds **Final image 1**, **Final image 2**, etc. to the frame list. Select a version to view it, develop its result or export it without recomputing; later changes to photos or stacking settings leave previous versions intact. Exporting a version does not create another one. Cancelled or failed operations do not add versions.

Versions retain 32-bit float linear RGB, the settings used, the mask, the crop and gap-filling comparison data when available. Each version has independent output development. **Save** embeds every version in the same `.stproj` file with lossless compression; reopening restores them.

Keep as many versions as you need: the app neither discards them automatically nor imposes a count limit. Each RGB result does, however, need about 12 bytes per pixel in memory—about 552 decimal MB for 46 MP—plus previews and optional comparison and reconstruction data. A project with many versions will take more time and disk space to save and recover.

Removing source photographs from the stack leaves completed versions available for the session. Save the project before closing it or starting another one so you can recover those versions later.

Follow the status in the bottom bar to see whether the app is detecting or cleaning trails, preparing frames, measuring luminosity, calculating a mean with rejection or combining images. During stacking, **Phase current/total**, for example **Phase 2/5 · Measure luminance**, appears alongside the region—sky, ground or whole image—and the current pass.

The total depends on your chosen methods, gap filling and cumulative saving. When saving a cumulative sequence, phase numbering continues across its images through final development; the photograph counter shows progress within the current phase.

It is normal for that counter to return to the first photo when the phase changes: statistical methods need to read photographs several times. The viewer starts showing an evolving image during **Combine frames**. Before then, measurement and rejection are preparing data rather than building the final trails.

The percentage covers the overall operation and reaches 100% when the new **Final image** is ready. When cumulative saving is enabled, the status identifies each output and its saving stage. Cancelling prevents an incomplete version from being added; completed cumulative files remain available.

### Choose sky and ground stacking

In **Stacking**, choose independent methods for **Sky** and **Ground**. The shared mask defines the sky; everything else is ground. **Edit mask…** and the mask status appear at the top. Method explanations are provided in tooltips.

| Method | Result in the chosen region |
| --- | --- |
| **Lighten** | Retains the brightest values. The initial choice for building star trails; it may also retain transient lights. |
| **Mean with rejection** | Averages observations after rejecting luminance outliers. Reduces noise and occasional lights in static regions; sky trails may become fainter. |
| **Darken** | Retains the complete RGB pixel from the frame with the lowest luminance. May help with transient illumination, but can darken shadows and attenuate trails. |
| **No stacking · reference photo** | Uses this region from the original photo selected when stacking starts. If a **Final image** is selected, uses the last selected original. |

When methods differ, the app automatically detects a [sky mask](manual-pages/sky-mask.en.html) when stacking if none exists. It is saved in the project and reused; use **Edit mask…** to refine the horizon, branches or leaves if needed. An existing mask is never replaced. **Feathering** blends both regions along the transition. Identical methods apply to the whole image without requiring a mask to separate regions; some additional effects still require one.

With **No stacking**, the section shows **Reference photo** and its name. The reference stays fixed during computation even if the viewer advances through other frames. It may be excluded from the stack; it retains its photo development and the framing produced by alignment and cropping. If it is no longer available, select another original before stacking. The reference path and both methods are saved with the project and each completed version.

**Improve background and stellar signal**, stellar noise reduction, comet fading and gap filling are available with **Lighten** in **Sky**. Other methods do not receive these effects; in particular, **No stacking** does not average or fade its reference region. Effect settings are retained when switching methods, but their controls are disabled while inapplicable. **Trails** method choices do not change **Timelapse** stacking.

Once you have chosen the methods and reference, click **Stack** to create another **Final image** for comparison with earlier versions. Pay particular attention to lights you want to remove: **Mean with rejection** or **Darken** cannot, by themselves, remove a defect or glow present in every photograph.

Settings that affect the whole sequence—alignment, cropping, order and cumulative saving—are under **General options**.

Enable **Align small frame shifts** to compensate for small camera translations. The app looks for a reference in the foreground of the first photo, so it needs texture in the landscape. If no reliable reference can be found, processing stops; disable alignment or use more suitable photographs. This correction does not resolve rotations or perspective changes, or follow the stars' movement.

Alignment can leave edges that are not covered by every photograph. Use **Crop to common area**, available with alignment, to remove those strips.

For small interruptions, **Reduce gaps between trails** tries to join sections with compatible direction and color. Use it for that kind of gap; a long pause may lie beyond what can be reconstructed.

You can also change the direction in which the result is built with **Process images in reverse order**. This reverses trail growth and comet direction while retaining the frame list order and the neighbors used for cleanup. With plain **Lighten**, the final result is the same in either direction.

## 9. Comet mode and cumulative saving

### Give trails a comet shape

**Comet mode** gives trails a bright head and a tail that fades away. Use it to suggest movement along the arcs. The name describes that shape; it does not search your photos for comets.

1. Stack a baseline with **Sky** on **Lighten** and comet off. Define a sky mask if the landscape needs protection.
2. Enable **Comet mode**. Start at 70% **Trail length** with **Fade both ends** unchecked.
3. Stack again and compare heads and tails at 100%. In normal order, the last processed photo supplies the bright head.
4. For an apparently shorter tail and a stronger head, try 30–50%. To retain more visible path, try 80–90%. These are starting points, not guaranteed lengths.
5. To put the head at the opposite end, enable reverse processing and restack. For a bright center with soft ends, enable **Fade both ends**.

| Choice | Expected effect |
| --- | --- |
| Low length | Stronger attenuation: much of the tail can disappear into the background. |
| High length | More of the path stays bright; fading becomes less pronounced. |
| 50% length | Linear fading of frame weights; perceived brightness also depends on development. |
| 100% length | No attenuation; useful for comparison with ordinary **Lighten**. |
| One end | Head at the end of processing order, tail toward the beginning. |
| Both ends | The middle of the sequence remains brightest; beginning and end fade. |
| **Reverse order** | Changes which end is recent. With both ends, the fading pattern is symmetric. |

As you reduce length, inspect faint stars too: their tails can disappear into the background before the brighter ones. The percentage changes brightness weights, so it does not correspond to an exact cut in pixels or arc length.

You need enough temporal path to judge the shape. One photograph cannot provide it, and two with both ends enabled cannot produce useful central fading either. Use a longer sequence for the comparison.

If the ground darkens too, define or correct the mask and **Ground** method before compensating with global exposure. If little changes, check **Sky** is on **Lighten**, length is below 100%, and you are viewing the new **Final image**.

### Cumulative saving: keep the stack as it grows

**Cumulative saving** writes intermediate images as photos are stacked. The first shows a short section of the trails; later images add more of their path. You can use them to pick the stage you like best or build an animation in another editor. Each file is a partial stack, rather than a copy of the original photo at that step.

To save the sequence:

1. Under **Stacking → Cumulative saving**, enable **Save sequence when stacking**.
2. Choose the destination folder. Each run creates a new subfolder.
3. Choose **PNG** to avoid further compression loss or **JPG** for smaller files.
4. Set how often to save and click **Stack**. **Export** saves only the final image.

With 100 processed photos and an interval of 10, you get ten images. Any remaining photos produce a final stage too. A shorter interval makes for a more gradual animation but writes more files.

The sequence retains the complete calculation's order and weights. With comet, early stages can be dark because the bright head has not arrived; with both ends, central brightness arrives midway through. The progress view may show a head or center early to help inspection, so it does not necessarily represent the first saved file.

For duration, FPS or trails that disappear as the movie advances, switch to **Timelapse**. **Cumulative saving** leaves you with a series of images; it does not create the movie itself.

### Result comparison

To make the difference easy to see, this example uses 41 synthetic photos processed by the app with identical development. In your photographs, the result will also depend on the sky and how you captured it.

<figure class="app-shot"><a class="zoom-image" href="manual-assets/result-comet.en.png" target="_blank" rel="noopener"><img src="manual-assets/result-comet.en.png" alt="The same sequence without comet, at 30%, at 80%, and with both ends at 50%. The mask protects the ground." loading="lazy"></a><figcaption>The same sequence without comet, at 30%, at 80%, and with both ends at 50%. The mask protects the ground.</figcaption></figure>

### Folder, format and saving interval

Use **Save every N photos** to choose how many contributions are added between saved images; the slider suggests 1 to 100. Files receive sequential numbers and always include the final stage, even if it does not complete the interval. Each click on **Stack** generates a new sequence, including when a result is already cached.

The sequence includes active corrections and, when alignment and cropping are enabled, uses the common framing calculated before images are saved. Allow time and disk space for this extra writing. If you need to cancel, completed stages remain available; only the unfinished file is removed.

## 10. Detecting and cleaning aircraft, satellites and other trails

Trail cleanup removes aircraft, satellite passes or other objects you do not want in the image. The app finds candidates and suggests a type; you choose which ones to remove. A meteor may be the best part of the night even if it appears among the detections.

There are two views to help you review:

- **Show masks by type** marks where trails were found. Color helps you locate them.
- **Show photo with trails removed** shows the correction. Hide the masks to see it clearly.

Each candidate's checkbox determines removal. Changing its type alone does not retain it: check that box too. If a correction damages a star or the horizon, uncheck the candidate and compare with the original trail.

### Detect and review, step by step

1. Import at least three consecutive frames with approximately fixed framing. Short trails may require more consecutive observations.
2. Click **Detect trails**. Cleaning need not be enabled to analyze. Wait for temporal validation before judging the final detections.
3. Browse frames. **Show masks by type** uses orange for aircraft, cyan for satellites, violet for meteors and yellow for unclassified trails.
4. Check/uncheck individual candidates and correct their type using the selector. Classification is an estimate, not a verified astronomical identification. Uncheck meteors or anything you wish to preserve.
5. **All/None** and the type checkboxes affect existing and future detections. **All** also enables **Stars**: uncheck **Stars** again to preserve the starry sky. A mixed state means individual exceptions; clicking it selects all candidates of that type again.
6. **Show photo with trails removed** previews an individual correction when a valid detection and two included neighbors exist. Hide colored masks to compare the image unobstructed.
7. Enable **Apply correction to stacking and export**, initially off, then stack/export. Missing or outdated analysis is performed first.

### What happens to the first and last photographs

To clean an aircraft or satellite trail, the app compares the photograph with an earlier and a later neighbor. At either end of the sequence, one of those references is missing, so the same correction is not possible.

**Use first and last photos as references only** lets those two photographs support cleanup of the inner frames without contributing to the final stack or video. The preference is initially checked, but takes effect only when cleaning is enabled and at least three photographs are available. If you need the endpoints in the result, uncheck it and inspect any trails that remain in them.

### When to run detection again

Changing the included photographs can require a new analysis because the available references change too. Run detection again after editing originals in another program as well. A new detection replaces your previous review, so finish preparing the sequence before spending time classifying candidates.

### Assess a difficult correction

Look closely at weak, curved or overlapping trails, and at areas where the reference photographs also contain passing lights. Cleanup may be incomplete in these cases, and glow extending beyond the trail mask can remain. If a correction removes detail you want to keep, uncheck that candidate and compare again.

Temporal cleanup does not support editing individual trail segments manually or defining a foreground mask specifically for that correction. The sky, development and pollution masks described later control other tools, so they cannot limit this correction.

## 11. Remove stars and keep other trails

**Stars** replaces detected stellar signal with an estimate of the surrounding background. It can help a meteor, aircraft or satellite stand out without stars competing for attention.

Here you want to remove some objects and keep others. Start with **None** and check only **Stars**; leave your subject unchecked. Then inspect the corrected photo and a new stack, since small remnants can become more visible when many photos are combined.

If you want stellar trails, leave this option off. To reduce grain while keeping stars, use **Align stars to reduce noise**.

### Remove stars, step by step

Find the option under **Trails → Trail cleaning → Trail selection → Stars**. Enabling it replaces detected stellar signal with an estimate of the local background. Follow these steps to apply it while retaining the aircraft, satellite or meteor you want to emphasize:

1. Import at least three consecutive, similarly framed photographs and click **Detect trails**. This also prepares stellar detections.
2. Uncheck aircraft, satellites or meteors you want to keep. Start with **None**, then enable only **Stars**. Avoid **All** for this purpose.
3. Enable **Show photo with trails removed** and hide masks to review the selected photograph. Stars use one global selection; there are no per-star controls in the candidate list.
4. Check bright and faint stars, elongated trails and landscape edges. Residual signal or changes to nearby detail are possible; complete stellar removal and preservation of every texture are not guaranteed.
5. Enable **Apply correction to stacking and export** and stack again. **Timelapse** can also use this correction because it shares cleaning selection.
6. Decide whether to include the first and last photographs. Stellar removal can be previewed at the endpoints using the adjacent photograph; aircraft and satellite cleaning still needs neighbors on both sides. **Use first and last photos as references only** excludes the endpoints while correction is enabled.

Stars starts disabled. Once you have reviewed the result, save the project to retain your selection. Remember that this is an automatic replacement of signal: the tool neither identifies objects astronomically nor lets you erase them individually by hand.

## 12. Sky mask, quality and reconstruction

### Noise, uneven background or gaps?

This section offers three ways to improve the sky. Choose according to what you see in your photo:

- **Sky noise reduction** combines neighboring photos with their stars aligned. It aims to reduce grain while keeping stellar signal.
- **Improve background and stellar signal** calculates a statistical background and combines it with stellar signal. It can help when **Lighten** retains a noisy background.
- **Trail filling** tries to bridge gaps between observations. Use it for interruptions in the arcs.

Try each on its own before combining them.

| Visible problem | Tool and starting point | What to compare |
| --- | --- | --- |
| **Sky** grain | Noise reduction: 2 neighbors per side, 60% | Background, faint stars and absence of doubling. |
| Uneven background and noise retained by **Lighten** | **Improve background and stellar signal** | Stellar separation and background texture. |
| Small regular interruptions | Conservative filling | Joined trails without thickening or bridges between different stars. |
| Intervals requiring motion estimation | Advanced experimental | Localized reconstruction matching observed paths. |
| Landscape affected by a sky effect | **Stacking** mask | Protected ground, including trees and buildings. |

### Reduce noise without losing detail

More neighbors supply more observations but require alignable movement and signal. With clouds or elongated stars, increasing radius may reduce consistency or add no improvement because uncertain alignments are skipped. Start with two and increase only after comparing. Low strength retains more of the original photo; high strength favors the aligned average.

Compare at 100% with the same development in both versions. Raising exposure or clarity in only one also makes more noise visible and weakens the comparison. Inspect clear sky, then faint stars, then branches against the horizon.

### Fill gaps between photos

Choose Conservative to try bridging small gaps before using the experimental mode. **Maximum gap (s)** limits the temporal interval considered for reconstruction; it is not a pixel distance or a promise to fill every pause of that duration. **Cadence without EXIF (s)** supplies frame timing when data is missing: use the real interval between captures rather than a value chosen to force more filling.

If your intervalometer took a photo every 30 seconds, use 30 seconds as fallback cadence when temporal data is absent. For a long pause, retain that fact and consider leaving a gap. Reconstruction estimates what happened between observations; it does not prove the trajectory of a star or object during the pause.

To see what filling added:

1. Stack with your chosen method.
2. Alternate **Before gap filling** and **Show result** over the same area.
3. Enable **Show reconstruction** to locate additions.
4. Check their direction and color. If bridges appear between different stars, lower **Maximum gap**, try Conservative, or disable filling and stack another version.

### Which mask does each tool use?

The stacking mask separates sky and ground and protects the landscape from sky effects. **Develop** masks determine regional adjustments per photograph; pollution masks determine where background is estimated and subtracted. A proposal can supply a starting point, but accepting a stacking mask does not automatically update every per-photo selection.

A **mask** defines the area affected by a tool. In the editor, use:

- **Polygon:** mark a broad region with vertices.
- **Add brush:** include sky left out of the selection.
- **Erase brush:** remove rocks, branches or buildings from the selection.
- **Radius:** change brush size.
- **Feathering:** blend the selected edge with its surroundings to soften the join.
- **Undo:** remove the last stroke or vertex.
- **Invert:** swap selected and protected areas.
- **Clear:** erase the selection to start again.

Click **Apply** to keep changes or discard the edit to recover the previous mask.

### Sky tools and mask editing

**Trails** groups these tools into four collapsible sections: **Stacking**, **Sky noise reduction**, **Light pollution** and **Trail gap filling**. Hover over controls to read contextual help. Expanded and collapsed states are preserved when switching languages.

**Sky noise reduction** in **Trails** is intended for fixed-camera sequences without a tracking mount. To try it, review the mask and enable **Align stars to reduce noise**. Neighboring photographs are aligned to calculate an average, but each photo retains its own stellar position before trails are formed.

**Neighboring frames per side** lets you choose 1 to 4, or up to 3–9 frames including the central one; the default is 2. **Strength (%)**, initially 60, determines the balance between that average and the original photograph. More neighbors mean more processing, and do not always improve the image: uncertain alignments are skipped, particularly with clouds, few stars or exposures that already show elongated stars.

The feature starts disabled and its configuration is saved with the project. It applies to **Trails**, not **Timelapse**.

To prepare the stacking mask:

1. Choose **Stacking → Edit mask…**. Editing opens in the main viewer over the first reference photo; sky is marked blue.
2. Look at the proposal. The saved stacking mask is used first. If none exists, the photo's **Develop** mask is copied with its edits and feathering. If neither exists, sky is detected.
3. Refine the horizon with the brushes. Around branches and leaves, erase vegetation and add only the openings of sky.
4. Adjust **Feathering** and inspect the edge at 100%. A high value can spill onto the ground.
5. Click **Apply** to save the common stacking mask, or discard to return to the previous one. Per-photo masks stay unchanged.

If the problem is in the accumulated background, try **Improve background and stellar signal**. It estimates a statistical background and retains stellar signal inside the mask, while you choose landscape processing separately in **Stacking → Ground**.

To join discontinuities, use **Sky gap filling** and choose conservative or advanced experimental; you can also leave it off. Conservative filling tries to close small gaps. Advanced reconstruction estimates motion from stars observed in different photographs, so it needs enough observations and can fail in difficult scenes. Set **Maximum gap (s)** and **Cadence without EXIF (s)** to match your capture: increasing those values does not guarantee more reliable detail.

After stacking, inspect gap filling with the row of three icons. From left to right, these are **Before gap filling** (return arrow), **Show result** (picture) and **Show reconstructed regions** (marked region). Hover to read their names, or reach them with <kbd>Tab</kbd> and activate them with <kbd>Enter</kbd> or <kbd>Space</kbd>.

These buttons change only what you see; they do not recompute the stack or alter the export. When comparing another tool, remember that it may use a different mask: the stacking mask is not a common automatic selection for every operation.

## 13. Light pollution

### Remove sky glow

**Light pollution reduction** estimates the smooth glow covering the sky and subtracts it from the image. It can help remove an artificial-light cast and make stars easier to distinguish from the background. Unlike lowering **Blacks**, it tries to correct that colored background before you finish the tones.

1. Select a representative original and review its mask to include sky while protecting ground, trees and buildings.
2. Compare before/after at 60% as a first trial. Inspect stars, the gradient near the horizon and diffuse structure.
3. Lower **Strength** if nebulosity disappears, blotches develop or the background looks empty. Increase gradually only if an unwanted smooth cast remains.
4. Use **Sky gain** to restore brightness after subtraction or lower it if the sky remains too bright. Gain cannot substitute for a correct mask.
5. Adjust **Sky transition** if a seam appears near the horizon. Too much transition can leave a weakly corrected strip; too little can expose an edge.
6. Enable correction, restack or regenerate video and compare the complete result. The comparison window can show the effect before application is enabled.

For a stable series, enable linking after preparing the source photo and inspecting destinations. Pollution linking also copies the mask; do not leave it active when each photo needs different geometry. A preset keeps values but does not replace destination masks. Review **Trails** and **Timelapse** separately.

Zero **Strength** with nonzero gain still changes the sky when the module is enabled. Disable the module for a comparison without any of its effects. Always inspect real structures such as the Milky Way and clouds before accepting strong reduction.

### Mask, gain and transition

Review this mask in the main viewer. The toolbar above the image lets you draw a polygon, refine it with add and erase brushes, change radius and feathering, undo, detect again, invert or clear the selection. Finish with **Apply selection** to keep your changes or **Discard selection** to recover the previous mask.

Before applying, check whether pollution linking is enabled: if so, the mask will also be copied to checked photos. Disable the link to refine only the active photo. Applying a preset instead preserves the geometry of destination masks.

Inspect branches and leaves at 100% when reviewing the automatic sky mask: fine, low-contrast vegetation can still be included. Use **Erase brush** on vegetation and **Add brush** inside sky openings. Excessive feathering can spill across their edges.

The three pollution adjustments have different jobs:

- **Strength (%):** how much background to subtract. It starts at 60; zero means no subtraction.
- **Sky gain (EV):** brightens or darkens after background subtraction. It starts at 0; +1 doubles the signal and −1 halves it. It still works at zero strength when the module is enabled.
- **Sky transition:** softens the correction's inner edge. A value of 0.02 means a radius of 2% of the image's shorter side.

All three values are saved in the project.

Find this correction under **Trails → Light pollution** or **Timelapse → Exposure and flicker**. It starts disabled and each module saves its own settings, so review them separately.

Select the photograph you want to adjust first. Enabling the link icon then copies its values and mask to checked photos and keeps subsequent changes synchronized. Disable it before adjusting only the active photo.

Choose **Review mask…** to inspect the automatic proposal. Correct rocks, trees and the horizon with the mask editor. **Detect sky again…** produces another proposal, replacing the stored mask only after applying. An empty mask returns to automatic mode. Adjust **Strength (%)**, initially 60; zero performs no subtraction.

**Compare before / after…** displays the active photo at the selected strength even while the option is disabled. Enable **Reduce background and color cast**, then stack or regenerate the video preview. If no mask was reviewed, one is generated during processing.

The correction estimates a smooth RGB background in linear light and subtracts it less strongly near the mask's inner edge. When adjusting individual photographs, that estimate is made for each frame. The aim is to retain stellar signal above the background, although absolute star-pixel values can decrease because they also included light pollution.

Look particularly closely at the Milky Way, nebulosity and clouds: some of their structure can be interpreted as background. If detail is lost, lower strength before continuing. The pollution mask is independent of the reconstruction mask, although the renderer can reuse its sky proposal when the latter does not yet exist.

## 14. Timelapse: selection, framing and animation

### Choose how the stars will appear

A **timelapse** plays many photos in succession to show a night's events in seconds. Choose how time appears to pass:

- **Normal:** each photo replaces the previous one. Stars move over the landscape.
- **Accumulative:** each frame keeps what has been stacked so far. Arcs gradually appear.
- **Moving trails:** only the latest N photos remain. Heads advance and older parts disappear, like tails traveling across the sky.

Start with **Normal** at 25 FPS. For a drawing animation, choose **Accumulative** and inspect the beginning and end. For tails traveling across the sky, choose **Moving trails** and start with a 30-photo window: a shorter window retains less path; a larger window keeps more history. If the window covers the full selection, early stages may resemble accumulation.

Comet adds temporal fading to trail modes. It does not extend the window or change source photographs. Define a mask to protect foreground and compare without comet first. In **Normal**, reconstruction and stacking options do not build arcs between output frames.

### Control growth and comet fading

In **Sequence and animation**, **Growth (s; 0 = automatic)** sets how long trails take to grow. In Accumulative, short durations group contributions from several photos per output without omitting them; long durations repeat states without motion interpolation. For example, 600 photos over 12 seconds at 25 FPS produce 300 output frames. Keep **Frame step** at 1 to retain all photos.

Use **Intro without trails (s)** if you want to present the moving sky first. This part plays individual photographs, then accumulation begins with the last intro shot; earlier photographs do not contribute to the final trail. With a short sequence, states repeat and a later shot is reserved so growth remains possible. A single photograph has no animated intro.

At the other end of the video, **Hold final result (s)** freezes the last stack, including its comet, to leave time to view it. These timings and growth duration accept 0–3600 seconds, rounded to complete frames. Use 0 to omit the intro or hold. The controls apply to trail animations: Normal ignores them, and Moving trails supports duration and hold but no intro without trails.

To add comet fading to accumulation, define the sky mask and enable **Comet fading** in **Trails and reconstruction**. Then decide how the tail should accompany the growth: under **Tail type**, **Proportional to trail** lengthens with the stack and expresses length as a percentage, while **Fixed length** uses age in selected shots.

Once you have chosen the shape, refine its brightness with **Fade curve** and **Minimum brightness (%)**. The first changes the curve—1 is linear and higher values emphasize the head—while the second determines how much older signal remains, from 0 to let it disappear to 100 to remove fading. In Moving trails, that signal remains only while its shot is within the window.

To fade stars while retaining the background, temporal comet estimates that background first and applies fading to stellar signal. This keeps the head at full intensity and preserves the chosen foreground method, but requires more processing passes. With few shots or persistent clouds, inspect the estimate carefully. Trails comet controls are independent.

After generating the preview, **Start**, **25 %**, **50 %**, **75 %** and **End** inspect growth checkpoints, excluding intro and hold. Regenerate the preview after editing settings. Controls persist with the project. The default configuration uses automatic duration with no intro or hold.

![Sequence and animation detail in Accumulative mode: range, introduction, growth and final hold.](manual-assets/animation-detail.en.jpg)

### What you can create with these tools

Choose the result you want to show first, then adjust the pace and tail appearance:

| I want to… | Starting configuration | What I will see |
| --- | --- | --- |
| Show the full night's arcs being drawn | **Accumulative**, comet off, intro without trails at 0 | Each output adds path and retains previous contributions without temporal fading. |
| Draw arcs with a bright head and a growing tail | **Accumulative**, comet on, **Proportional to trail** tail | Trails grow while their older parts become fainter. A minimum brightness above 0 helps retain a visible history. |
| Follow a head with a tail of stable length | **Accumulative**, comet on, **Fixed length**, minimum brightness at 0 | Older signal fades according to its age, even though it remains part of the accumulation. |
| Make tails travel while old shots disappear | **Moving trails**, limited window and optional comet | Only the recent window remains; no contribution survives after leaving it. |
| Present moving stars, draw trails and leave time to view the result | **Accumulative**, intro without trails, growth duration and final hold | One video runs through all three phases. You can combine it with comet. |

The difference between a fixed tail and a moving window is what remains. In Accumulative, **Minimum brightness (%)** can retain faint signal from the entire accumulated path. In Moving trails, shots leaving the window disappear even when minimum brightness is above 0.

### Example: draw trails with comet fading

This recipe shows trails growing with a prominent head while retaining a faint record of their path. The values are starting points; stellar brightness, clouds and spacing between photos affect the result.

1. Import the sequence and review which photos are included. Prepare aircraft and satellite corrections if needed.
2. In **Timelapse → Sequence and animation**, choose **Accumulative**, the desired range and **Frame step: 1**. Leave **Intro without trails (s): 0** so the whole range contributes to the trail.
3. In **Format and framing**, choose **25 FPS** and **1080p** for the first trial. In **Sequence and animation**, set **Growth: 12 s** and **Hold final result: 3 s**.
4. In **Trails and reconstruction**, open **Sky mask…**. Check the horizon and keep foreground outside the sky before enabling **Comet fading**.
5. Choose **Tail type: Proportional to trail**, **Tail length: 70 %**, **Fade curve: 2** and **Minimum brightness: 15 %**. This highlights the head while retaining a faint record of older contributions.
6. Click **Preview** or press <kbd>F5</kbd>. Use **Start**, **25 %**, **50 %**, **75 %** and **End** to inspect growth. Also play the full video to judge its pace and the final three seconds.
7. For a more visible tail, increase its length, lower the fade curve value or raise minimum brightness. To concentrate light near the head, make the opposite changes. Change one control at a time and regenerate the preview.
8. Restore the full range if you tested a short section, then export the **MP4**. You can also export an image sequence for assembly in another editor.

With 600 selected photos and these settings, without an intro, growth produces 300 frames: each incorporates two photos. The hold adds 75, making the video **15 seconds** long. To produce growth without fading, turn comet off and retain the same timings.

### Add an introduction without trails

To begin with moving stars and then draw the arcs, add **Intro without trails: 2 s** to the recipe above. With 600 selected photos at 25 FPS, the intro shows the first 50; accumulation starts at photo 50 and continues through photo 600. Photos 1–49 appear in the intro but do not contribute to the final arc. Total duration is **2 s intro + 12 s growth + 3 s hold = 17 s**, or 425 frames.

The intro cannot turn stars that are already elongated in the original photos into points. To start with point stars, the capture exposure must have retained that appearance. If there are too few photos for the requested intro, states repeat: increasing time does not add new stellar positions.

To retain the whole selected range in the final trail, leave the intro at 0. The final hold freezes the completed stack; the head stops advancing and the tail does not continue fading during that hold.

### Choose a tail and understand its length

**Proportional to trail** suits a tail that lengthens as the arcs are drawn. **Tail length (%)** refers to the stack available at that moment: a smaller percentage concentrates brightness into less of the path. A value of 100 % covers the whole current path but still applies fading. To remove temporal fading, turn comet off or set **Minimum brightness (%)** to 100.

**Fixed length** suits a stable temporal distance behind the head. **Fixed tail (shots)** counts selected photos, not video frames or seconds. For example, a 30-shot tail reaches minimum brightness at an age of 30 photos. If growth adds two photos per output, that age corresponds to 15 video steps. Changing duration changes how quickly the tail is traversed; it does not change the control's unit.

**Fade curve** controls how brightness falls within the tail: 1 is linear; above 1, light concentrates closer to the head; below 1, more brightness remains in the middle part. **Minimum brightness (%)** determines the signal retained at the old end of the tail. A value of 0 lets it disappear; a small value leaves a record of the path. In all cases, inspect the result on your own photos.

### If growth does not look as expected

| What I notice | What to check |
| --- | --- |
| Gaps between trail segments | Keep **Frame step** at 1. Shortening **Growth** preserves accumulative contributions but does not fill pauses already present in the capture. Review gap-filling options if appropriate. |
| A longer video moves in jumps or stays still for some steps | More outputs were requested than available states, so states repeat. Reduce duration or use more photos; new motion is not interpolated. |
| The tail disappears too soon | Increase its length, lower **Fade curve** or raise **Minimum brightness (%)**. In Moving trails, also check the window size. |
| The entire trail looks equally bright | Check that comet is enabled and minimum brightness is below 100 %. Lower that minimum or increase the fade curve to highlight the head. |
| The final arc starts later than expected | Check **Intro without trails (s)**: accumulation starts at its final photo, not the first photo of the range. |
| Percentage checkpoints do not show the intro or hold | Those buttons inspect growth only. Use playback or the position control to browse every phase. |
| Comet seems to affect foreground or the sky changes unexpectedly | Review the sky mask and compare with comet off. Few shots, persistent clouds or changing light limit background estimation. |

### Set the pace and framing

1. Use **First frame** and **Last** to choose the part of the sequence to show.
2. Leave **Frame step** at 1 to start. This decides whether to use every photo or every Nth photo: a larger step shortens the film but can make motion jumpy.
3. Choose **FPS**, the number of frames played each second.
4. Choose resolution and, if needed, set a **Fixed crop**. This crop stays the same throughout the film.
5. Enable **Reverse order** to play the night backward.

With automatic growth and no intro or hold, 300 output frames at 25 FPS last 12 seconds and at 50 FPS last 6 seconds. Step 2 over 300 photos leaves 150 outputs and 6 seconds at 25 FPS, before other exclusions. Use the application's actual summary for the final count when setting a duration.

Choose 1080p for a quick trial and 4K for more detail when sources allow. Original retains resolution for sequences intended for another editor. **Fixed crop** removes an edge or centers interest; inspect beginning, middle and end to ensure the subject stays within the rectangle. The crop remains fixed throughout the video.

### Result comparison

To make the difference easy to see, this example uses 41 synthetic photos processed by the app with identical development. In your photographs, the result will also depend on the sky and how you captured it.

<figure class="app-shot"><a class="zoom-image" href="manual-assets/result-timelapse.en.png" target="_blank" rel="noopener"><img src="manual-assets/result-timelapse.en.png" alt="Output 41 in Normal, Accumulative and Moving trails with a 10-photo window. These stills show retained paths rather than animated playback." loading="lazy"></a><figcaption>Output 41 in <strong>Normal</strong>, <strong>Accumulative</strong> and <strong>Moving trails</strong> with a 10-photo window. These stills show retained paths rather than animated playback.</figcaption></figure>

### Range, format and framing

Choose any of the three modes under **Sequence and animation**.

- **First frame:** where the range begins, counting from 1 among included photos.
- **Last:** where it ends; enter 0 to use the rest of the sequence.
- **Frame step:** spacing between photos used. At 1, all are used; at 2, every other photo is used.
- **Reverse order:** plays the range backward.

Endpoints reserved as cleanup references do not produce output frames. Duration is output count divided by FPS: 300 at 25 FPS lasts 12 seconds. Intro and hold timings add outputs; long growth can repeat states, but the app does not interpolate new stellar positions. Check the summary for the total duration.

In **Format and framing**, choose 24, 25, 30, 50 or 60 FPS and an output resolution. **1080p** and **4K** set maximum heights of 1080 and 2160 pixels, preserving proportions without enlarging small images. For further work in another editor, **Original · sequences** retains native image resolution; this option is unavailable for MP4.

To change composition, open **Fixed crop…**, drag the rectangle that will define the output, then apply or cancel the selection. The same crop is used throughout the video, without animated pan or zoom.

Under **Trails and reconstruction**, adjust moving-window length, comet fading, mask, improved stacking and filling. **Normal** mode skips stacking and trail reconstruction. Temporal comet fading needs a sky mask to protect foreground.

## 15. Exposure, deflicker and playback

A timelapse may be too dark, or its brightness may jump between photos. Use **Exposure** for the first problem and **Reduce flicker** for the second. Start with an uncorrected preview so you can see which one needs attention.

### Smooth brightness jumps

1. Generate a preview of a section where the jump is visible.
2. Enable **Reduce flicker** and open **Reference region…**. Choose a broad, stable area without headlights or lights present in only some photos.
3. Try a **Temporal radius** of 10 frames. This sets how many neighboring frames on each side are considered when smoothing brightness; a larger radius covers more time.
4. Regenerate and play the same section. Check that jumps become smoother while the progression of dawn or dusk remains.
5. If a local flash changes the brightness of the whole picture, choose another reference region before increasing radius.

The curves help you see what changed: orange is original brightness and cyan is corrected brightness. Watch the film too; a smooth curve alone does not ensure a good transition.

### Review without exporting every trial

The **preview** is a temporary, reduced copy of the movie for trying settings. Use play/pause, the frame buttons or the position slider to move through it. Regenerate after changing photos or settings: moving the position does not calculate pending changes.

Before exporting:

- Restore the full range if you tested only a short section.
- Watch the beginning, middle, end and lighting transitions.
- Check duration. Preview playback speed depends on the computer; file playback depends on frame count and FPS.

### Exposure and playback settings

For sliders with a default value, double-click the bar to restore it without resetting other controls. When a control has a numeric field, double-click the bar rather than the text. This also works on the corresponding controls in **Trails** and the mask editor.

If you have already prepared originals in **Trails**, enable **Apply photo development** to bring their adjustments into the video, including **Sky** and **Ground** regions. The option starts off and uses each photo's development rather than **Final image** development. Since it does not interpolate settings between photographs, check that different values do not cause sudden changes in brightness or color.

Use **Exposure (EV)**, from −10 to +10 EV, to change the brightness of the whole video. If the problem is variation between photographs, use **Reduce flicker** instead. It calculates compensation from the reference region and temporal radius, limiting each photo's correction to try to preserve gradual changes.

You can drag numeric controls or type a value and confirm it with <kbd>Enter</kbd>; <kbd>Escape</kbd> restores the current value. Counts require whole numbers. Some sliders extend their suggested range if you type a larger value, while others retain fixed limits, such as exposure or percentage strength.

Previews are stored temporarily with a 2 GB limit. If you reach it, shorten the chosen range and generate another trial. A reduced preview does not measure native-resolution export performance.

## 16. Exporting images and videos

### JPG, PNG, TIFF or video?

| Need | Suggested output | What to retain or inspect |
| --- | --- | --- |
| Share a photograph | High-quality JPG | Compression around stars and dark gradients. |
| An image without further compression loss | PNG | Output is still 8 bits per channel. |
| Continue development with more latitude | 16-bit TIFF per channel | Larger files; cannot recover source detail already clipped. |
| Watch or share a film | MP4, 1080p or 4K | Play the final file to check motion and duration. |
| Assemble or grade video elsewhere | TIFF sequence, Original when appropriate | Enough disk space and FPS chosen in the destination editor. |
| Revise processing decisions | .stproj project and originals | An exported file does not replace the project. |

### What will be exported?

With a **Final image** selected, Export saves that version and its development even if you have changed settings for the next stack. To obtain those changes, click **Stack** and select the new version. Without a selected version, a required stack is calculated using current settings; distinguish this from exporting an already completed version.

### Develop and export a single photo

You do not need a sequence to use development:

1. Leave one original included and select its row rather than an older **Final image**.
2. Adjust **Develop** and, if needed, **Light pollution**.
3. In **Trails**, use methods that do not require a reference photo for this individual output.
4. Click **Export** and choose the file.

It saves at native resolution with regional development and pollution correction from the active module. No **Final image** is created and no stacking is needed. With one photo, **Timelapse** also exports an image.

After saving, open the file and look at color and the details you worked on most. Play a movie through to the end and check its duration. Export calculates the output rather than saving a reduced screenshot of the viewer.

### Save the image or movie

In **Trails**, click **Export** to choose the folder, name and format. JPG is practical for sharing, PNG avoids further compression loss, and TIFF retains 16 bits per channel for continued development. The dialog also provides **JPEG quality** and the destination path for checking before you save.

This choice matters because every **Trails** stack, including plain **Lighten** without effects, uses linear RGB with 32-bit floating-point samples. Previews and JPG/PNG outputs use 8 bits per channel, so TIFF provides more room for further editing. The app prevents overwriting imported originals, though preservation of all their EXIF metadata is not guaranteed.

To save a photograph:

1. Select **Trails** and click **Export**. If there is no valid cached result, processing uses current settings.
2. Click **Browse…** to select the folder, enter the **Name** and choose JPG, PNG or TIFF. Change the folder with Browse rather than typing directly in its field.
3. For JPG, set **JPEG quality** from 10 to 100 in steps of 10; higher quality usually produces a larger file. PNG and TIFF do not use this setting. Check **Resulting file** and click **Export** to confirm. Replacing an existing output requires confirmation.

### Save a movie or an image sequence

- **MP4:** a movie ready for playback, in H.264 without audio. Encoding uses Windows Media Foundation.
- **Sequence:** a folder of numbered images, one per video frame. Use it to assemble a movie or work on color in another editor.

To export from **Timelapse**:

1. Check the range and FPS.
2. For a movie, choose **Export MP4…** at 1080p or 4K. Dimensions are adjusted to even numbers.
3. For images, choose **Export sequence…**, select PNG, JPG or TIFF, and choose a folder. A new subfolder is created. TIFF allows native resolution and 16 bits per channel.

If Windows cannot encode the MP4, export a sequence and assemble it in another editor.

Once you are happy with the preview, export to generate the file or sequence using current settings. If you need to cancel, completed sequence frames remain available but the partial file is removed. This prevents an incomplete MP4 from appearing as a finished export.

Completed **Timelapse** exports also create an **.export.json** file beside the video or sequence folder. It records frame order, settings and output details so you can review how the result was generated. It is not another video and does not contain the originals. Keep it with your project and application log when investigating an export issue.

## 17. Progress on the Windows taskbar

While a sequence is being processed, the StarTrail Studio taskbar icon shows progress. You can see whether work is still running even when the window is minimized.

- A **percentage bar** follows the progress shown in the app.
- A **moving activity indicator** means work is underway in a phase without a measurable percentage, such as preparation.
- The indicator clears on completion, cancellation or failure. The next operation starts from zero.

Read this percentage as progress through the work rather than a countdown. For a still stack it covers all phases, while other operations may restart it when they reach the next phase.

Return to the window to see the current phase, errors or result. Use the app's cancel button to stop processing, and save the project after completion to retain your work.

## 18. Keyboard shortcuts

When trying adjustments, press **F5** to recalculate without returning to the menu. Save your work with **Ctrl+S** and export with **Ctrl+E**. Before using the latter, check the active module: it exports an image in **Trails**, or a video in **Timelapse** with several photographs.

For numeric input:

- Type a value and press **Enter** to confirm it.
- Press **Escape** to abandon the entry and restore the previous value.
- If a slider has a default, double-click its bar to restore it. Other controls stay as they were.

### Shortcut list

| Shortcut | Action |
| --- | --- |
| <kbd>F1</kbd> | Open the user guide in the interface language. |
| <span class="key-combination"><kbd>Ctrl</kbd> + <kbd>N</kbd></span> | New project. |
| <span class="key-combination"><kbd>Ctrl</kbd> + <kbd>O</kbd></span> | Open project. |
| <span class="key-combination"><kbd>Ctrl</kbd> + <kbd>S</kbd></span> | Save project. |
| <span class="key-combination"><kbd>Ctrl</kbd> + <kbd>Z</kbd></span> | **Undo** the latest project change. |
| <span class="key-combination"><kbd>Ctrl</kbd> + <kbd>I</kbd></span> | **Add images**. |
| <kbd>F5</kbd> | Stack in **Trails**; generate preview in **Timelapse**. |
| <span class="key-combination"><kbd>Ctrl</kbd> + <kbd>E</kbd></span> | Export image in **Trails**; MP4 in **Timelapse**. |
| <kbd>Enter</kbd> / <kbd>Space</kbd> in the viewer | Toggle fit and actual size. |
| <kbd>Enter</kbd> / <kbd>Escape</kbd> in numeric entry | Confirm / restore the previous value. |

## 19. Troubleshooting and limits

### When the result is not what you expected

| Unexpected result | Focused check |
| --- | --- |
| Changing an effect exports the same image | Check whether an older **Final image** is selected. Stack again and select the new version. |
| Comet darkens the landscape | Review the sky mask and **Ground** method; compare with comet off. |
| Comet or filling cannot be enabled | Choose **Lighten** for **Sky**; other methods retain values without applying them. |
| **Ground** comes from the wrong photo | Check **Reference photo** immediately before **Stack** and select the intended original. |
| Averaging attenuates my stars | Use **Lighten** for **Sky**; reserve **Mean with rejection** for static regions when you want arcs. |
| A seam appears on the horizon | Review that effect's mask, feathering and regional adjustment strength. |
| Noise reduction doubles stars | Lower strength or neighbors, compare without reduction, and inspect signal and mask. |
| Filling bridges different stars | Compare Before/Result and reconstruction; lower the interval or use Conservative. |
| Pollution correction removes diffuse structure | Lower strength and inspect the mask; structure may have been interpreted as background. |
| The series abruptly changes color or brightness | Review per-photo development, links and **Apply photo development** before increasing deflicker. |
| The video loses its beginning or end | Check range, step and use of endpoints as cleanup references. |
| Stack is unavailable for one photo | Export its development; ordinary stacking needs more than one input. |

To find the cause, try a few photos that show the problem and change one setting at a time. Keep the project and an earlier version for comparison.

### Other problems and limits

| Situation | What to check |
| --- | --- |
| Stack/detect is disabled | Finish the active operation and include valid, same-size photographs. Detection requires at least three. |
| A correction is not visible | Check its toggle, candidate selection and analysis validity; restack or regenerate the preview. |
| Early comet output is dark | Cumulative steps include only photographs already processed with their final weights. |
| A mask includes landscape | Edit it before reconstruction or background correction; automatic proposals are not infallible. |
| Alignment fails | Use textured foreground or disable alignment; rotation and perspective are unsupported. |
| Project photographs are missing | Restore their original paths or import them into another project. |
| High memory use or slow processing | Try fewer frames, disable advanced reconstruction and close other apps. Native-resolution output is more demanding than preview. |
| MP4 export fails | Check free space, destination and Windows multimedia components; export a sequence instead. |
| An error dialog appears | Copy the details and note photos, settings and version. Logs are in `%LOCALAPPDATA%\StarTrail Studio\Logs`. |

If your workflow relies on other RAW formats, dark/bias/flat calibration or general curve editing, prepare or finish that work in another tool: StarTrail Studio does not include those features. It also has no automatic updates or cloud synchronization. You can work without signing in, and processing does not send photographs to external services.

Detection and reconstruction accuracy depend on the scene, so inspect corrected areas before treating an export as final.

## 20. Suggested workflows and glossary

Here are three complete workflows, from your photos to export. Choose the one closest to what you want to do. The example values get you started; you can then adjust them for your own photos.

- [Clean star trails](#recipe-trails): a still image of continuous star trails, removing aircraft or satellites you do not want to keep.
- [Less sky noise with a protected foreground](#recipe-sky-noise): reduce sky grain without smearing the landscape or removing the trails.
- [A clean timelapse](#recipe-timelapse): a film with natural stellar motion and smooth changes in exposure.

### Clean star trails

#### When this helps

You have a tripod-mounted sequence and want to combine the stars' paths into one image. Some photographs contain aircraft or satellites. The aim is to retain stars and any meteors you want while correcting only unwanted trails.

#### Before you start

Temporal cleaning needs at least three consecutive photographs of the same framing and dimensions; short trails may need more. Import the whole sequence and save the project. RAW or 16-bit TIFF retains more input information; JPEG is also supported.

Start in **Trails → Lighten**, with comet, gap filling, improved stacking and sky noise reduction off. Enable camera alignment only for small camera shifts: it does not track the stars.

#### Step by step

1. **Make a reference stack.** Review the included photos and exclude shaken frames or lights you do not want to combine. Leave correction off and click **Stack** to see your starting result.
2. **Detect trails.** Under **Trail cleaning**, click **Detect trails** and wait for temporal validation to finish. Analysis does not require correction to be enabled yet.
3. **Choose what to retain.** Browse frames with **Show masks by type**. Uncheck candidates you want to preserve. Leave **Stars** unchecked; if you used **All**, uncheck **Stars** again.
4. **Inspect the cleanup.** Enable **Show photo with trails removed** and hide the masks. Check the corrected area and any stars crossing it. If a correction damages detail, uncheck that candidate.
5. **Choose how to handle endpoints.** Enable **Apply correction to stacking and export**. With **Use first and last photos as references only**, those two photos help clean interior frames but do not contribute to the result. Turning it off includes them; aircraft or satellite trails at the endpoints may remain because neighbors on both sides are unavailable.
6. **Stack and develop the result.** Click **Stack** again. Select **Final image** to adjust exposure, white balance and contrast. Restack after changing input-photo development.
7. **Save the image and project.** Export 16-bit TIFF per channel for further editing, or JPG for sharing. Save the project too, to retain selections and settings.

#### Before calling it finished

At 100%, inspect former aircraft trails, crossings with stars and the horizon. Stars should remain present and unchecked candidates should be retained. Check that omitting endpoints has not shortened the stellar paths more than intended.

If an unwanted trail remains, check that its candidate and the correction toggle are enabled, then stack again. If stars have disappeared instead, check that stellar removal is not selected. Once the base is clean, you can add comet or gap filling and evaluate each effect separately.

Read more about [detection and cleaning](manual-pages/trail-cleanup.en.html), [development](manual-pages/develop.en.html) and [export](manual-pages/export.en.html).

### Less sky noise with a protected foreground

#### When this helps

The landscape stays fixed while stars move between frames. You want star trails over a less grainy sky while retaining sharp rocks, trees and buildings. This recipe is intended for a fixed camera without a tracking mount.

#### Before you start

Prepare consecutive photos with enough stellar signal. Starting with two neighbors per side is most useful with at least five photographs; endpoint frames use the available neighbors. Already elongated stars, clouds or too few stars can make alignment difficult.

Start with **Neighboring frames per side: 2** and **Strength: 60%**. Keep improved stacking, comet and gap filling off for the first comparison. You can retain cleanup already reviewed in the previous recipe.

#### Step by step

1. **Save a reference without noise reduction.** Stack with **Align stars to reduce noise** off and export a TIFF. This lets you compare the same framing without relying on visual memory.
2. **Define the sky.** Open **Stacking → Edit mask…**. Protect the foreground and inspect the horizon at 100%. Around branches and leaves, erase vegetation from the selection and add only the sky openings.
3. **Enable reduction.** Under **Sky noise reduction**, enable **Align stars to reduce noise**, with two neighbors per side and 60% strength. This sky alignment is separate from camera-shift compensation.
4. **Stack again.** The app combines neighboring frames by aligning their stellar signal before trails are accumulated. Processing takes longer; uncertain alignments are skipped.
5. **Compare at 100%.** Export the new result and compare it with the reference TIFF. Inspect background grain, faint stars and the landscape boundary; avoid judging only a fit-to-window preview.
6. **Change one setting at a time.** If stars appear doubled or develop halos, lower strength or the number of neighbors and restack. For a stable sequence, try three or four neighbors per side and check whether they improve the result.
7. **Finish development and export.** Once the comparison is satisfactory, adjust **Final image** and export 16-bit TIFF per channel. Test **Improve background and stellar signal** in a separate comparison if you also want to evaluate its statistical background processing.

#### Before calling it finished

Look for reduced grain without doubled stars, lost faint signal or altered foreground texture. Pay particular attention to trees and branches against the sky.

If the landscape changes, refine the mask and stack again before adjusting strength. If stars still deform, disable this reduction for the sequence and keep the reference version. The aim is to reduce noise while retaining each frame's stellar position as trails are built, rather than turning accumulated arcs into point stars.

See [sky masks and noise reduction](manual-pages/sky-mask.en.html) and [stacking options](manual-pages/stacking.en.html).

### A clean timelapse

#### When this helps

You want a film of stars moving over a fixed landscape, without accumulating trails from one photo to the next. Start in **Normal** mode. **Accumulative** and **Moving trails** produce different types of animation.

#### Before you start

Review sequence order and exclude photos you do not want to play. To remove aircraft or satellites, prepare cleanup in **Trails** using the first recipe: included photos and cleanup decisions are shared between modules.

Calculate duration from **output frames**, not simply imported photographs: 300 frames at 25 FPS last 12 seconds. Range, frame step and cleanup reference endpoints can reduce that count. Check the **Timelapse** summary.

Start with **Normal**, **25 FPS**, **1080p**, a frame step of **1** and reverse order off. Leave deflicker off until you have checked whether it is needed.

#### Step by step

1. **Try a short section.** In **Timelapse**, select part of the sequence with **First frame** and **Last**. Keep **Frame step: 1** to inspect every output frame in that section.
2. **Prepare the framing.** Select 1080p and 25 FPS. Use **Fixed crop…** if needed, checking that important parts of the scene stay inside the rectangle.
3. **Generate and navigate the preview.** Click **Generate preview**. Play it or move the position control to the beginning, middle and end. A paused preview shows only its current frame: check that stars change position as you advance.
4. **Correct flicker if it occurs.** If brightness jumps between frames, enable **Reduce flicker** and choose a broad, stable **Reference region…**, avoiding headlights, floodlights and clouds moving in or out. A temporal radius of 10 frames is a starting point. Regenerate the preview and check that natural light transitions remain.
5. **Choose whether to include photo development.** Enable **Apply photo development** to include individual adjustments prepared in **Trails**. It does not use **Final image** development or interpolate adjustments between photos; check for jumps if their values differ.
6. **Restore the full range.** To use the whole included sequence, return to **First frame: 1**, **Last: 0** and **Frame step: 1**. Check duration and regenerate the preview after your changes.
7. **Export and inspect the file.** Export MP4 at 1080p or 4K for playback. For further editing or color treatment in another editor, export a 16-bit TIFF sequence per channel. Play the exported result to verify motion, framing and duration.

#### Before calling it finished

In **Normal** mode, the landscape may remain still while stars move. Review several points in the sequence, light transitions and the displayed duration. If endpoint photos are reserved for cleanup references, they should not generate output frames.

If the video looks like a still image, browse different preview positions and check that there is more than one output frame and different photographs within the range. If motion is correct but the video is too short, include more photos, reduce frame step or choose a lower FPS. In this mode, changing FPS changes duration without creating intermediate frames.

See [sequence and framing](manual-pages/timelapse-sequence.en.html), [exposure and flicker](manual-pages/timelapse-exposure.en.html) and [export](manual-pages/export.en.html).

### Concepts used in the recipes

| Term | Meaning in StarTrail Studio |
| --- | --- |
| Frame / photograph | An input photograph; a video frame is an output image. |
| Included | A checkbox determines whether a photograph participates in processing. |
| Selected | A highlighted row for viewing or syncing; does not change inclusion. |
| Candidate | A detected trail to review; its automatic classification is approximate. |
| Mask | A region receiving an effect; trail, sky and pollution masks have different purposes. |
| EV | **Exposure** stop: +1 doubles and −1 halves the signal. |
| FPS | **Frames** per second; higher FPS shorten video for the same number of images. |
| Project | References and decisions saved in .stproj; original photographs are still needed. |
| Preview | A review view, possibly reduced; regenerate it after changes. |
| Export | A final image, video or sequence saved to disk. |
