# Game Mode scoring

The rules are implemented in `Assets/Scripts/Gameplay/BloomChallengeEngine.cs`. BloomChallenge manages runs and persistence; BloomUIChallengeFeedback displays the result.

## Judgments

| Input | Effect |
| --- | --- |
| Correct key within PerfectWindow | Perfect: full note credit; increments hits, combo and progress. |
| Correct key outside PerfectWindow but within GoodWindow | Good: 60% note credit; increments hits, combo and progress. |
| Target expires | Miss: no credit; resets current combo and advances to the next target. |
| Wrong key | Feedback only: no score deduction, combo reset or target advance. Some early non-target movement is classified as Travel. |
| Outside the hit window | No credit or target advance; rejected input is not queued as a melody note. |
| During countdown | No live sound, score or queued input. A fresh gesture is required after Go. |

Red `Miss` text on a key is used for both wrong-key and missed-beat feedback. A red wrong-key indication does not itself subtract points.

## Score and percentages

```text
Score = round[100 * (Perfect + 0.6 * Good) / total notes]
Accuracy = 100 * Hits / (Hits + Misses)
Timing = 100 * (Perfect + 0.6 * Good) / Hits
```

Score is clamped to 0-100. Empty denominators give zero for Accuracy and Timing. Rounding uses the current C# `Math.Round()` default: exact midpoint values round to the nearest even integer.

Accuracy counts successful notes, not timing quality or wrong-key attempts. All Good therefore gives **60 points, 100% Accuracy and 60% Timing**. Combo does not multiply the score.

Example: 10 Perfect, 5 Good and 5 Miss out of 20 notes gives 65 points and 75% Accuracy.

## Timing windows

Windows are centered on each target time and calculated by BloomChart in `Assets/Scripts/Music/BloomSongs.cs`. They depend on the song and selected speed. Adjacent windows are capped to prevent overlap.

Approximate windows at 1.00x in the currently tested arrangement:

| Song | Perfect | Total valid hit range |
| --- | --- | --- |
| Happy Birthday | +/-186 ms | +/-338 ms |
| Ukko Nooa | +/-165 ms | +/-299 ms |
| Ode to Joy | +/-200 ms | +/-480 ms |
| Canon in D | +/-200 ms | +/-480 ms |
| Fur Elise | +/-200 ms | +/-480 ms |

The total valid range includes Perfect; the remainder is Good. Countdown input is blocked even if it would otherwise fall inside the first note's early window. Displayed values are rounded; the chart's calculated values control judgment.

Arduino input uses a default 250 ms scoring offset. This compensates judgment time; it does not delay sound. It is an assumption to validate with the physical setup, not a measured latency claim.

## Stars and completion

The first matching condition applies:

| Stars | Condition |
| --- | --- |
| 5 | Score >=95 and Accuracy >=98%. |
| 4 | Score >=85 and Accuracy >=90%. |
| 3 | Score >=70. |
| 2 | Score >=50. |
| 1 | Score >0. |
| 0 | Score =0, or the run ends early. |

Missed targets advance automatically. The run finishes once every target has been judged, including an expired final target; it does not wait indefinitely for the last key. Completed results have a short presentation delay so the final attack is not covered immediately by the popup.

Ending early counts remaining notes as Miss, retains earned points, awards no stars and does not update personal bests. Cancelling during countdown is not a scored attempt.

## History

Recent attempts are stored locally through PlayerPrefs, with a limit of 100. Comparisons use the same song, speed and chart version. Completed runs can update personal bests. Older arrangement attempts can remain visible but are distinguished from current comparable attempts.

Free play and Practice have no challenge score. Guidance is a demonstration; Replay plays recorded performance data.
