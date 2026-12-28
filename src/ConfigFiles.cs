using System.Collections.Generic;
namespace Halo
{
    public partial class Config
    {
        TermSet term; public TermSet Term { get { return term ?? (term = new TermSet()); } set { term = value; } }
        NotesSet notes; public NotesSet Notes { get { if (notes == null) notes = new NotesSet(); if (notes.Languages == null) notes.Languages = new List<string>(); return notes; } set { notes = value; } }
    }
    // Halo's own terminal window. Off: the terminal of Windows opens as it is.
    public class TermSet { public bool Own { get; set; } public bool Keys { get; set; } public bool Menu { get; set; } public TermSet() { Own = Keys = Menu = true; } }   // Keys: the everyday shortcuts; Menu: a menu under the right button
    public class NotesSet
    {
        public bool Spell { get; set; }                  // red line under words that are spelled wrong
        public List<string> Languages { get; set; }      // "nl-NL", "en-GB"; empty = the languages of this PC
        public bool Folded { get; set; }                 // the list on the left is folded away
        public bool AskedText { get; set; }              // the question "open text files with Halo Notes?" comes only once
        public bool AskedPictures { get; set; }
        public NotesSet() { Spell = true; Languages = new List<string>(); }
    }
}
