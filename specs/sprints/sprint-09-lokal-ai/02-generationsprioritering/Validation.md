# Validering af generationsprioritering

| Prøve | Forventet resultat |
|---|---|
| En bedsteforælder og en oldeforælder mangler hver en forælder og har hver en kilde med sted og periode. Den fjernere opgave har lavere person-id. | Den manglende oldeforælder prioriteres. Forslaget forklarer, at den handler om generation tre, selv om opslaget går via bedsteforælderen. |
| Den nærmere opgaves afgrænsede kilder fjernes via forskningsloggen. | En fjernere opgave med en afgrænset kilde kan vælges. Forslaget forklarer, at de afgrænsede opslag for den nærmere opgave er udtømte. |
| En forælder har modstridende registreringer, og der findes et afgrænset opslag. | Opgaven behandles som en afklaring af den nærmere ane og prioriteres sammen med andre aneopgaver på samme dybde. |
| Nimble er valgt, og der findes opgaver i flere generationer. | Kun kandidater fra den prioriterede generation og afgrænsning sendes til modellen. Ved utilstrækkelige oplysninger vises C#-opgaven. |
| Brug **Find noget med mindst mulig indsats** med en konkret, fjern opgave og en uafgrænset, nær opgave. | Den konkrete opgave kan komme først. Ved lige konkrete opgaver kommer den nærmeste først. |
| Samme ane optræder via en kortere og en længere familiegren. | Opgaven oprettes én gang med den korteste afstand til udgangspunktet. |
