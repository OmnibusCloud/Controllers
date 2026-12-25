# Roadmap

What is known, wanted and not built yet, by controller. An entry says what is missing and what it would change for a
user; it is no promise of a date. What a controller does today is in its README.

## Vision 1.1, with Render 1.26

Most of these need a new word or field in a document, and a document's name stands for a closed list: they come together,
under the documents' next names.

- **Labels that do not depend on the lens or the shutter.** Cycles writes the object index from the first sample of a
  pixel, so depth of field and motion blur scatter the masks. A second render of one sample, with the lens and the shutter
  closed, gives the index alone and leaves the images as they are; switching both off in the scene would take them out of
  the images as well, so the controller does not. Until then `Render.ValidateBlend` warns of them, and of half-transparent
  surfaces, whose labels stay a matter of chance ([What labels do not follow](Render/OutWit.Controller.Render/README.md#what-labels-do-not-follow)).
- **Copies of one object in the inventory.** Instanced collections, Geometry Nodes and particles give every copy one
  label. The inventory should count the copies by `pass_index`, so that the preflight can warn with a word of its own.
- **A word in the preflight for what `Render.ValidateBlend` says in sentences** (a missing texture, a simulation that is
  not baked). `VisionDataset` refuses such a template already; `VisionPreflight` leaves its caller to read the inventory.
- **Warnings and one more alarm in the documents.** The report should say what the run was warned of, where the job's log
  does now, and raise an alarm for a chunk without any object in a dataset that has them.
- **A tolerance for slivers.** In a very crowded scene an object that shows one pixel in one copy and none in the other is
  a disagreement, which counts as a lie and sends every unchecked chunk out twice more. An object of a pixel or two should
  be allowed to appear or vanish.
- **A machine whose answers are refused for their content** should start the recheck round, as a machine whose copies
  disagree does.

## Vision on the server

- **Archives read as streams.** Every activity that reads the answers opens a temporary copy of every archive, so a large
  dataset takes its size on the server's disk twice for some hours, and is read once for each of up to four activities.
  Reading the stored blob as a stream, once, would end both.
- **Progress and cancellation in the settlement.** It says nothing while it reads and does not look at a cancel.

## Checks

- **A kit with what real scenes have**: objects in front of each other and at the frame's edge, copies, a cut-out texture.
  The kit of today has none of them.
- **A GPU in the checks.** The hosted runners have none that Cycles can use: what a GPU renders is measured by hand.
