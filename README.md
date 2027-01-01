# TinyPower

hi. yellow blob makes fn+q switch how hard your laptop works.

<img src=".github/screens.webp" width="780" alt="TinyPower three times: sleepy with a leaf on his head in eco, calm in balanced, and wide awake with a red lightning bolt in performance">

> [!IMPORTANT]
> he is **only** for the gigabyte aero x16 1vh. on any other laptop he just closes himself and does nothing.

**[download TinyPower](https://github.com/tinyblobs/TinyPower/releases/latest)** for windows 11.

### how it works

1. get TinyPower.zip from there, right-click it and pick "extract all". put the folder somewhere like documents.
2. open TinyPower.exe. windows asks if you want to allow it. click yes.
3. right-click his icon next to the clock and tick "start with windows". can't see it? click the little ^ arrow down there.
4. press fn+q. every press goes to the next one:
   * eco, the lazy one
   * balanced, the normal one
   * performance, the "i'm gaming, leave me alone" one

that's the whole manual ;-;

### how much slower is it really?

i tested it plugged in, against performance:

| | graphics | processor |
| --- | --- | --- |
| balanced | 9% slower | the same |
| eco | 11% slower | 18% slower |

so for games use performance. for homework it really doesn't matter :P

### the other questions

windows says it doesn't know him? true, i'm not a big company :P click "more info", then "run anyway". if you got him from some random site and not from here, don't.

the rest is in [START-HERE.txt](START-HERE.txt), even how to get rid of him. he'll remember this.

### for nerds

* 27 kb. c#, with the .net that comes with windows. no gigabyte software needed.
* he switches windows' own power mode, and the laptop's firmware mode goes with it.
* nothing runs while his window is closed.
* [source/build.cmd](source/build.cmd) builds him with the compiler that's already on your pc.

mit license. use it, change it, share it. just keep my name on it.

-dani
