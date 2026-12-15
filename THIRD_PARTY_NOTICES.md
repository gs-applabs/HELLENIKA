# Third-party notices

The MIT licence in `LICENSE` covers the HELLENIKA program code only. The components and
material below keep their own terms.

## Software

| Component | Use | Licence |
|---|---|---|
| .NET runtime and WPF (Microsoft) | included in the installed program | MIT, https://github.com/dotnet/runtime/blob/main/LICENSE.TXT and https://github.com/dotnet/wpf/blob/main/LICENSE.TXT |
| Imazen.WebP.NativeRuntime.win-x64 1.6.1 | packaging of the native WebP libraries | MIT, Copyright 2017-2026 Imazen LLC |
| libwebp, libsharpyuv (Google) | WebP image decoding | BSD 3-Clause, below |
| Inno Setup | installer | Inno Setup License, `installer/languages/INNO-LICENSE.txt` |
| Inno Setup Greek messages (`Greek.isl`) | installer language | attribution inside the file; see `installer/languages/README.md` |
| Opsis.UI colour tokens and design rules | appearance | MIT, Copyright 2026 gs-applabs |

## Texts and translations

Source, credit and licence of each text come from the library file. The program shows them in the
reader (side panel, sources) and adds them to every export and printed edition.


### Sophocles: Jebb English historical translations (SOPH03)

- Sophocles, *The Trachiniae*, translated by Richard C. Jebb, Cambridge University Press, 1892, vol. 5. Modernized by [Perseus Digital Library, Tufts University](https://www.perseus.tufts.edu/). [Pinned TEI source](https://github.com/PerseusDL/canonical-greekLit/blob/daa9bbe6fd77ade271b9fd90838dddd1edb6ea55/data/tlg0011/tlg001/tlg0011.tlg001.perseus-eng3.xml); Git blob `587b18ca1af41f2ebe26cd0d79240876582838c8`.
- Sophocles, *The Oedipus at Colonus*, translated by Richard C. Jebb, Cambridge University Press, 1889, vol. 2. Modernized by [Perseus Digital Library, Tufts University](https://www.perseus.tufts.edu/). [Pinned TEI source](https://github.com/PerseusDL/canonical-greekLit/blob/daa9bbe6fd77ade271b9fd90838dddd1edb6ea55/data/tlg0011/tlg007/tlg0011.tlg007.perseus-eng2.xml); Git blob `71e862b9346290aed2bdb2ccc3606507d3447381`.

The Perseus digital editions and the extracted/adapted rows in SOPH02 are provided under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/), not MIT. Adaptations: XML to plain text, whitespace normalization, explicit speaker/stage/gap/deletion markup, local card numbering alignment, and redistribution of the Aphrodite phrase at the Colonus 681/693 boundary. This does not claim independent philological certification. Any corrections to the Perseus texts must be offered back to Perseus; the present changes are local alignment/formatting, not corrections to the source TEI.

### SOPH11 — additional Jebb restorations and local editorial adaptations

- *Ajax*, Richard C. Jebb, modernized by Perseus Digital Library, Tufts University. [Pinned TEI](https://github.com/PerseusDL/canonical-greekLit/blob/daa9bbe6fd77ade271b9fd90838dddd1edb6ea55/data/tlg0011/tlg003/tlg0011.tlg003.perseus-eng2.xml), blob `a290b08693b24c78cf92059355f266a8f649fe86`, cards 815 and 1376. The TEI main title is Ajax; its sourceDesc subtitle incorrectly says Antigone, so no uncertain bibliographic volume/date is asserted here.
- *Oedipus Tyrannus*, Richard C. Jebb, Cambridge University Press, 1887, vol. 1. Modernized by Perseus Digital Library, Tufts University. [Pinned TEI](https://github.com/PerseusDL/canonical-greekLit/blob/daa9bbe6fd77ade271b9fd90838dddd1edb6ea55/data/tlg0011/tlg004/tlg0011.tlg004.perseus-eng2.xml), blob `ba604c533c83242f84f7cda637568e2fa04acd11`, cards 678 and 1286.
- *Electra*, Richard C. Jebb, Cambridge University Press, 1894, vol. 6. Modernized by Perseus Digital Library, Tufts University. [Pinned TEI](https://github.com/PerseusDL/canonical-greekLit/blob/daa9bbe6fd77ade271b9fd90838dddd1edb6ea55/data/tlg0011/tlg005/tlg0011.tlg005.perseus-eng2.xml), blob `ed9dbdba20df24b0de0949ac9bd1c1904ebfdf9e`, cards 23 (existing text boundary) and 1398.
- *Oedipus at Colonus*, Richard C. Jebb, [1917 edition, Wikisource](https://en.wikisource.org/wiki/Tragedies_of_Sophocles_(Jebb_1917)/Oedipus_at_Colonus), public-domain historical wording for the counterfactual clause at Greek ref 542. The rest of the card retains its Perseus attribution.

The Perseus-derived rows remain under CC BY-SA 4.0. Local changes: card redistribution, speaker correction at Colonus 1737, copyediting of existing translations, TEI extraction with speaker/stage/deletion/gap annotations, and the explicitly credited 1917 variant. The original TEI is unmodified. Corrections intended for the source publisher are not represented as submitted or accepted. Independent editorial review remains pending.

## Artwork

Author portraits, as recorded in the library file (`cover-designs.json`):

| File | Credit | Licence | Source |
|---|---|---|---|
| `bust-abe.jpg` | Bibi Saint-Pol | Public domain | https://commons.wikimedia.org/wiki/File:Homeros_Glyptothek_Munich_273.jpg |
| `bust-apu.jpg` | Marie-Lan Nguyen | Public domain | https://commons.wikimedia.org/wiki/File:Bust_Sappho_Musei_Capitolini_MC1164.jpg |
| `bust-boa.jpg` | Marie-Lan Nguyen | Public domain | https://commons.wikimedia.org/wiki/File:Pindar_Musei_Capitolini_MC586.jpg |
| `bust-buo.jpg` | Marie-Lan Nguyen | Public domain | https://commons.wikimedia.org/wiki/File:Sophocles_Musei_Capitolini_MC560.jpg |
| `bust-bww.jpg` | J.-L. Pagel / Wikimedia Commons | Public domain | https://commons.wikimedia.org/wiki/File:Hippocrates.png |
| `bust-cbm.jpg` | Marie-Lan Nguyen | Public domain | https://commons.wikimedia.org/wiki/File:Euripides_Pio-Clementino_Inv302.jpg |
| `bust-daw.jpg` | Alexander Mayatsky / αρχική περικοπή Ficaia | CC BY-SA 4.0 | https://commons.wikimedia.org/wiki/File:Bust_of_Aristophanes_%28cropped%29.jpg |
| `bust-dny.jpg` | E. S. Shuckburgh, Greece (1908), σ. 165 | CC0 1.0 | https://commons.wikimedia.org/wiki/File:Greece_from_the_Coming_of_the_Hellenes_to_AD._14%2C_page_165%2C_Thucydides.jpg |
| `bust-dpm.jpg` | E. S. Shuckburgh, Greece, σ. 201 | CC0 1.0 | https://commons.wikimedia.org/wiki/File:Greece_from_the_Coming_of_the_Hellenes_to_AD._14%2C_page_201%2C_Socrates.jpg |
| `bust-elu.jpg` | The Metropolitan Museum of Art / διασκευή Wikimedia Commons | CC0 1.0 | https://commons.wikimedia.org/wiki/File:Herodotus-bust-noBG.png |
| `bust-emo.jpg` | athenswalk | CC0 1.0 | https://commons.wikimedia.org/wiki/File:Aeschylus_bust._.jpg |
| `bust-ezq.jpg` | Jona Lendering | CC0 1.0 | https://commons.wikimedia.org/wiki/File:Xenophon_bust.jpg |
| `bust-ffk.jpg` | Marie-Lan Nguyen | Public domain | https://commons.wikimedia.org/wiki/File:Plato_Silanio_Louvre_Ma3654.jpg |
| `bust-ffu.jpg` | W. J. Bryan & F. W. Halsey, World’s Famous Orations (1906), σ. 97 | Public domain | https://www.worldhistory.org/image/16397/the-bust-of-isocrates/ |
| `bust-frs.jpg` | ChrisO | Public domain | https://commons.wikimedia.org/wiki/File:Antisthenes_bust.jpg |
| `bust-fsm.jpg` | Marie-Lan Nguyen | Public domain | https://commons.wikimedia.org/wiki/File:Domesthenes_Musei_Capitolini_MC535.jpg |
| `bust-hbm.jpg` | Wikimedia Commons | Public domain | https://commons.wikimedia.org/wiki/File:Aeschines_bust.jpg |
| `bust-hgw.jpg` | Jastrow / διασκευή Wikimedia Commons | CC0 1.0 | https://commons.wikimedia.org/wiki/File:Aristotle_transparent.png |
| `bust-hps.jpg` | Abba00001111 | CC BY-SA 4.0 | https://commons.wikimedia.org/wiki/File:Menander_bust.jpg |
| `bust-hui.jpg` | E. S. Shuckburgh, Greece, σ. 257 | CC0 1.0 | https://commons.wikimedia.org/wiki/File:Greece_from_the_Coming_of_the_Hellenes_to_AD._14%2C_page_257%2C_Epicurus.jpg |
| `bust-kms.jpg` | The Metropolitan Museum of Art, Fletcher Fund, 1924 | CC0 1.0 | https://www.metmuseum.org/art/collection/search/251787 |
| `bust-ljk.jpg` | Enquiry into Plants, τ. 1 (William Heinemann, 1916) | Public domain | https://commons.wikimedia.org/wiki/File:Bust_of_Theophrastus_from_Villa_Albani.png |
| `bust-okg.jpg` | Odysses | CC BY-SA 4.0 | https://commons.wikimedia.org/wiki/File:Plutarch_at_Delphi.jpg |
| `bust-qmm.jpg` | Samizambak | CC BY-SA 4.0 | https://commons.wikimedia.org/wiki/File:Bust_of_Galen_on_the_Ege_University_Campus.jpg |
| `bust-qpy.jpg` | Marie-Lan Nguyen / Wikimedia Commons | CC BY 2.5 | https://commons.wikimedia.org/wiki/File:Marcus_Aurelius_Louvre_MR561_n01.jpg |

The library file records only titles, not an author or licence, for the 68 cover scenes
and no rights statement for the series emblem. Their rights must be documented before public
distribution.

## libwebp licence

Copyright (c) 2010, Google Inc. All rights reserved.

Redistribution and use in source and binary forms, with or without modification, are permitted
provided that the following conditions are met:

  * Redistributions of source code must retain the above copyright notice, this list of conditions
    and the following disclaimer.
  * Redistributions in binary form must reproduce the above copyright notice, this list of
    conditions and the following disclaimer in the documentation and/or other materials provided
    with the distribution.
  * Neither the name of Google nor the names of its contributors may be used to endorse or promote
    products derived from this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND ANY EXPRESS OR
IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND
FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR
CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER
IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT
OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

## MIT licence text

Applies to the components marked MIT above, with their respective copyright holders.

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and
associated documentation files (the "Software"), to deal in the Software without restriction,
including without limitation the rights to use, copy, modify, merge, publish, distribute,
sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or
substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT
NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM,
DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT
OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

### Sophocles, Antigone — SOPH06 editorial restoration

Richard C. Jebb, *The Antigone* (Cambridge University Press, 1891, vol. 3), modernized by [Perseus Digital Library, Tufts University](https://www.perseus.tufts.edu/). [Pinned TEI](https://github.com/PerseusDL/canonical-greekLit/blob/daa9bbe6fd77ade271b9fd90838dddd1edb6ea55/data/tlg0011/tlg002/tlg0011.tlg002.perseus-eng2.xml) (Git blob 8b85d91113d555e9733b1caa6a3633e6f5154833), [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). The existing card 332 is recovered into local ref 315 with whitespace normalization, not retranslated. Local ref 929 speaker label is aligned with the canonical Greek; no historical English prose is rewritten. Any corrections to the Perseus source must be offered back to Perseus; this change is local alignment. Independent review pending.
