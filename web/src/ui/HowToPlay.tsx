// How to play: the game on one screen, in our own words (verified against the rulebook).
import { TimingMark } from "./Card";
import "./howto.css";

export function HowToPlay({ onBack }: { onBack: () => void }) {
  return (
    <div className="howto">
      <header><button className="btn btn-quiet" onClick={onBack}>‹ Back</button><h1 className="display">How to play</h1></header>

      <section className="lead">
        <p>You lead a Celtic clan on an island that grows as it is explored. Win by meeting a claim to the
          throne while holding a <b>Pretender</b> token when the new year begins.</p>
      </section>

      <section>
        <h2 className="display">Three claims to the throne</h2>
        <ol className="claims">
          <li><b>Leadership.</b> You are chieftain (most clans) of territories holding six or more <em>other</em> players' clans in total.</li>
          <li><b>Religion.</b> You have clans in territories holding six or more Sanctuaries in total.</li>
          <li><b>Land.</b> You have clans in six or more territories.</li>
        </ol>
        <p>Each <b>Deed</b> you earn counts as one extra towards a single claim. When you meet a claim on your
          turn you may take a Pretender token. At the next Assembly, the Pretender meeting the most claims wins.
          On a tie the Brenn wins if among them; otherwise the game goes on.</p>
      </section>

      <section>
        <h2 className="display">A year on the island</h2>
        <div className="steps">
          <div><span className="eyebrow">1 · Assembly</span><p>The chieftain of the Capital becomes the <b>Brenn</b>. Chieftains take their territory's Advantage card. Then everyone drafts Action cards: keep one, pass the rest, keep two, pass, keep three. You end with four.</p></div>
          <div><span className="eyebrow">2 · Season</span><p>Starting with the Brenn, each turn you <b>play a Season card</b>, <b>pass</b>, or <b>take a Pretender token</b>. The season ends when everyone passes in a row. Action cards are then discarded; Epic Tales stay in your hand.</p></div>
        </div>
      </section>

      <section>
        <h2 className="display">Cards</h2>
        <p className="timings"><TimingMark timing="Season" /> <b>Season</b> cards are played as your turn. Tap the card, then the territory where it should act (or let the game pick the best spot).</p>
        <p className="timings"><TimingMark timing="Triskel" /> <b>Triskel</b> cards are played when their moment comes: the game offers them to you then, for example to cancel a card, answer an attack, or act after your turn.</p>
        <p>Action cards are drafted each year. Epic Tales come from Sanctuaries and other cards, and you keep them. Advantage cards belong to each territory's chieftain.</p>
      </section>

      <section>
        <h2 className="display">Clashes</h2>
        <p>Moving clans into a territory with other players' clans starts a clash. First, players may shelter clans in that territory's Citadels. Then, in turn, each player with exposed clans makes a maneuver: <b>Attack</b> (the target loses a clan or discards an Action card), <b>Withdraw</b> to a neighbouring territory you lead, or play a Triskel card. The clash ends when only one player has exposed clans left, or when everyone agrees to stop.</p>
      </section>

      <p className="fine">INIS is a board game by Christian Martinez, published by Matagot. This is an unofficial fan adaptation with original art and rules text.</p>
    </div>
  );
}
