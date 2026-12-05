import { LegalPage, Contact } from "../_legal/LegalPage";
import { OPERATOR } from "../_legal/details";

export const metadata = { title: "Terms", alternates: { canonical: "/terms" } };

export default function Terms() {
  return <LegalPage title="Terms of play">
    <p className="legal-box">The short version: be fair, be decent, and remember the game is free and may change. Break the rules and we may ban your account.</p>

    <p>These terms are an agreement between you and {OPERATOR} (&quot;we&quot;) about using Rune Duel. By creating an account you agree to them and to our <a href="/privacy">Privacy policy</a>.</p>

    <h2>Your account</h2>
    <ul>
      <li>You must be 13 or older to play.</li>
      <li>One account per person. Keep your password to yourself. You are responsible for what happens on your account.</li>
      <li>Your username and motto must not be rude, hateful, sexual, or pretend to be someone else, including our staff.</li>
    </ul>

    <h2>Playing fair</h2>
    <p>Do not:</p>
    <ul>
      <li>Cheat, use bots or scripts, or use bugs to your advantage. If you find a bug, please tell us.</li>
      <li>Lose duels on purpose to help another player, or use several accounts to climb the ladder.</li>
      <li>Attack, overload or try to break into the game or other players&apos; accounts.</li>
      <li>Harass, threaten or insult other players.</li>
    </ul>
    <p>You can report a player from their profile. We look at every report.</p>

    <h2>Coins, gems and items</h2>
    <p>Coins, gems, items, talismans and other things in the game are part of the game. They have no real-money value, cannot be sold or swapped outside the game, and do not belong to you as property. We may rebalance, change or remove them as the game develops. Seasons end and leagues reset as described in the game.</p>

    <h2>If you break these terms</h2>
    <p>We may warn you, reset progress gained unfairly, change your username, or suspend or ban your account. For serious cases we may do this without warning.</p>

    <h2>The game may change</h2>
    <p>Rune Duel is free and still growing. We may change, pause or stop parts of it, take it down for maintenance, or end it. We try to keep it running smoothly but cannot promise it will always be available or free of bugs.</p>

    <h2>Our responsibility</h2>
    <p>The game is provided &quot;as is&quot;. As far as the law allows, we are not responsible for losses caused by using the game or by it being unavailable. Nothing here takes away rights you have by law that cannot be removed.</p>

    <h2>Leaving</h2>
    <p>You can stop playing and delete your account at any time from your profile.</p>

    <h2>Changes to these terms</h2>
    <p>If we change these terms, we will update the date at the top and tell players about important changes in the game. If you keep playing after that, you accept the new terms.</p>

    <h2>Contact</h2>
    <p>Questions or problems: <Contact />.</p>
  </LegalPage>;
}
