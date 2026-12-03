import Mathlib
import WitProof

/-!
A tool of the tests, never the controller's: Lean's own reading of texts, token by token, and the
tables of the profile's environment, for the language layer to be held against.

The texts are read by Lean's reader of tokens (`tokenFn`, the function every parser of a token
calls) with the token table of the environment, from the start of a text to its end, as Lean
reads it between two tokens (`whitespace`, which skips blanks and comments). The two stretches
whose characters a parser reads by rules of its own are read as their parsers read them: a
documentation comment (its opening token, then its body to the matching end; a comment here
never spells either, since comments nest) and an interpolated
string behind `s!`, `m!` or `f!` (its pieces and the code between them). Before a text is read,
the namespaces it opens are opened, so that their scoped tokens are in the table.

The tool runs when Lean elaborates this file (`lean WitProofTokens.lean`), with the profile and
the controller's module on Lean's search path, and reads three variables of its environment:

  WIT_TOKENS_IN      a file of JSON lines, one text a line: {"name", "text", "opens"}
  WIT_TOKENS_OUT     the file it writes, one line a text: {"name", "tokens": [[start, end, kind]],
                     "gaps": [[start, end]], "errors": [[at, message]]}, every place a byte of the
                     text's UTF-8; a gap is what Lean skips between two tokens
  WIT_TOKENS_TABLES  the file it writes the tables to: {"tokens": [...], "commands": [...],
                     "kinds": {...}, "axioms": [...]}: every token of the environment's table, the
                     first tokens of the parsers of the category `command`, the kinds of syntax
                     those parsers make, by their first token, and the axioms of the environment
                     a theorem can rest on

A kind is `atom`, `ident`, `str`, `num`, `char`, `name`, `scientific`, `doc` (a documentation
comment, opening to closing) or `piece` (a piece of an interpolated string).
-/

open Lean Parser

namespace WitProofTokens

def place (start stop : Nat) (kind : String) : Json :=
  Json.arr #[toJson start, toJson stop, Json.str kind]

def gap (start stop : Nat) : Json :=
  Json.arr #[toJson start, toJson stop]

/-- The kind of a literal's node; none for any other node. -/
def literalKind (kind : SyntaxNodeKind) : Option String :=
  if kind == strLitKind then some "str"
  else if kind == numLitKind then some "num"
  else if kind == charLitKind then some "char"
  else if kind == nameLitKind then some "name"
  else if kind == scientificLitKind then some "scientific"
  else none

/-- The tokens of a syntax tree, each with its place: what a parser of its own read. -/
partial def walk (stx : Syntax) (piece : Bool) (out : Array Json) : Array Json :=
  match stx with
  | Lean.Syntax.atom info value =>
    match info.getPos?, info.getTailPos? with
    | some start, some stop =>
      let kind := if piece && value.startsWith "\"" || piece && value.startsWith "}" then "piece" else "atom"
      out.push (place start.byteIdx stop.byteIdx kind)
    | _, _ => out
  | Lean.Syntax.ident info .. =>
    match info.getPos?, info.getTailPos? with
    | some start, some stop => out.push (place start.byteIdx stop.byteIdx "ident")
    | _, _ => out
  | Lean.Syntax.node _ kind args =>
    match literalKind kind, stx.getPos?, stx.getTailPos? with
    | some name, some start, some stop => out.push (place start.byteIdx stop.byteIdx name)
    | _, _, _ => args.foldl (fun acc arg => walk arg piece acc) out
  | _ => out

/-- The kind of the token a run of `tokenFn` left on the stack. -/
def tokenKind (stx : Syntax) : String :=
  match stx with
  | Lean.Syntax.atom _ _ => "atom"
  | Lean.Syntax.ident .. => "ident"
  | Lean.Syntax.node _ kind _ => (literalKind kind).getD "node"
  | _ => "missing"

/-- Lean's reading of one text, token by token. -/
def read (env : Environment) (tokens : TokenTable) (text : String) : Json := Id.run do
  let ictx := mkInputContext text "<text>"
  let pmctx : ParserModuleContext := { env := env, options := {} }
  let interpolated := (interpolatedStr termParser).fn
  let mut found : Array Json := #[]
  let mut gaps : Array Json := #[]
  let mut errors : Array Json := #[]
  let first := whitespace.run ictx pmctx tokens (mkParserState text)
  gaps := gaps.push (gap 0 first.pos.byteIdx)
  let mut pos := first.pos
  let mut fuel := text.utf8ByteSize + 2
  while fuel > 0 && !text.atEnd pos do
    fuel := fuel - 1
    let s := (tokenFn []).run ictx pmctx tokens ((mkParserState text).setPos pos)
    if s.hasError then
      errors := errors.push (Json.arr #[toJson pos.byteIdx, Json.str (toString s.errorMsg)])
      let skipped := whitespace.run ictx pmctx tokens ((mkParserState text).setPos (text.next pos))
      gaps := gaps.push (gap (text.next pos).byteIdx skipped.pos.byteIdx)
      pos := skipped.pos
    else
      let stx := s.stxStack.back
      let stop := (stx.getTailPos?.map (fun p => p.byteIdx)).getD s.pos.byteIdx
      match stx with
      | Lean.Syntax.atom _ value =>
        if value == "/--" || value == "/-!" then
          -- A documentation comment: its body is read to the matching end, as its parser does.
          let body := (finishCommentBlock true 1).run ictx pmctx tokens ((mkParserState text).setPos s.pos)
          let after := whitespace.run ictx pmctx tokens ((mkParserState text).setPos body.pos)
          found := found.push (place pos.byteIdx body.pos.byteIdx "doc")
          gaps := gaps.push (gap body.pos.byteIdx after.pos.byteIdx)
          pos := after.pos
        else if (value == "s!" || value == "m!" || value == "f!") && text.get s.pos == '"' then
          -- An interpolated string: its pieces and the code between them, as its parser reads them.
          found := found.push (place pos.byteIdx stop "atom")
          gaps := gaps.push (gap stop s.pos.byteIdx)
          let inner := interpolated.run ictx pmctx tokens ((mkParserState text).setPos s.pos)
          if inner.hasError then
            errors := errors.push (Json.arr #[toJson s.pos.byteIdx, Json.str (toString inner.errorMsg)])
            pos := s.pos
          else
            found := walk inner.stxStack.back true found
            let close := (inner.stxStack.back.getTailPos?.map (fun p => p.byteIdx)).getD inner.pos.byteIdx
            gaps := gaps.push (gap close inner.pos.byteIdx)
            pos := inner.pos
        else
          found := found.push (place pos.byteIdx stop "atom")
          gaps := gaps.push (gap stop s.pos.byteIdx)
          pos := s.pos
      | _ =>
        found := found.push (place pos.byteIdx stop (tokenKind stx))
        gaps := gaps.push (gap stop s.pos.byteIdx)
        pos := s.pos
  return Json.mkObj [("tokens", Json.arr found), ("gaps", Json.arr gaps), ("errors", Json.arr errors)]

/-- The namespaces an entry of `open` activates the scoped syntax of: names, `scoped` and names, a namespace and `hiding`; not a list in parentheses. -/
def opened (entry : String) : List Name :=
  let words := (entry.splitOn " ").filter (fun word => !word.isEmpty)
  match words with
  | "scoped" :: names => names.map String.toName
  | name :: "hiding" :: _ => [name.toName]
  | names => if names.any (fun word => word.startsWith "(") then [] else names.map String.toName

/-- The token table with the scoped syntax of some namespaces active. -/
def tableWith (env : Environment) (opens : Array String) : TokenTable :=
  let active := opens.foldl (fun acc entry => (opened entry).foldl (fun inner ns => parserExtension.activateScoped inner ns) acc) env
  getTokenTable active

/-- The first tokens of the parsers of the category `command`, each with the kinds of syntax those parsers make. -/
def commandStarts (env : Environment) : Array (Prod String (Array String)) := Id.run do
  let mut starts : Array (Prod String (Array String)) := #[]
  if let some category := (parserExtension.getState env).categories.find? `command then
    for (key, parsers) in category.tables.leadingTable do
      let kinds := parsers.foldl (fun acc (entry : Prod Parser Nat) => entry.1.info.collectKinds acc) ({} : SyntaxNodeKindSet)
      starts := starts.push (key.toString (escape := false), kinds.toList.toArray.map (fun pair => pair.1.toString))
  return starts

/-- The axioms a theorem can rest on: every axiom of the environment that is not marked unsafe. -/
def axioms (env : Environment) : Array String :=
  env.constants.fold (fun (acc : Array String) (name : Name) (info : ConstantInfo) =>
    match info with
    | Lean.ConstantInfo.axiomInfo value => if value.isUnsafe then acc else acc.push (name.toString (escape := false))
    | _ => acc) #[]

/-- The tables of the environment: every token, the first tokens of the parsers of commands with their kinds, and the axioms. -/
def tables (env : Environment) : Json :=
  let all := (getTokenTable env).findPrefix ""
  let starts := commandStarts env
  Json.mkObj [("tokens", Json.arr (all.map Json.str)),
    ("commands", Json.arr (starts.map (fun entry => Json.str entry.1))),
    ("kinds", Json.mkObj (starts.toList.map (fun entry => (entry.1, Json.arr (entry.2.map Json.str))))),
    ("axioms", Json.arr ((axioms env).map Json.str))]

def run : CoreM Unit := do
  let input := (<- IO.getEnv "WIT_TOKENS_IN").getD ""
  let output := (<- IO.getEnv "WIT_TOKENS_OUT").getD ""
  let tablesOut := (<- IO.getEnv "WIT_TOKENS_TABLES").getD ""
  let env <- getEnv
  unless tablesOut.isEmpty do
    IO.FS.writeFile tablesOut ((tables env).compress ++ "\n")
  unless input.isEmpty || output.isEmpty do
    let lines <- IO.FS.lines input
    let handle <- IO.FS.Handle.mk output IO.FS.Mode.write
    for line in lines do
      match Json.parse line with
      | Except.error message => handle.putStrLn (Json.mkObj [("name", Json.str ""), ("errors", Json.arr #[Json.str message])]).compress
      | Except.ok item =>
        let name := (item.getObjValAs? String "name").toOption.getD ""
        let text := (item.getObjValAs? String "text").toOption.getD ""
        let opens := (item.getObjValAs? (Array String) "opens").toOption.getD #[]
        let reading := read env (tableWith env opens) text
        handle.putStrLn (reading.setObjVal! "name" (Json.str name)).compress
    handle.flush

end WitProofTokens

set_option maxHeartbeats 0 in
#eval WitProofTokens.run
