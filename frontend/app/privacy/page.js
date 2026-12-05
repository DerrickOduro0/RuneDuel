import { LegalPage, Contact } from "../_legal/LegalPage";
import { OPERATOR } from "../_legal/details";

export const metadata = { title: "Privacy policy", alternates: { canonical: "/privacy" } };

export default function Privacy() {
  return <LegalPage title="Privacy policy">
    <p className="legal-box">The short version: we keep what we need to run your account and your duels. We never sell your data, show ads or use tracking cookies. You can delete your account at any time from your profile.</p>

    <p>Rune Duel is run by {OPERATOR} (&quot;we&quot;). This page explains what we collect, why, and what you can do about it.</p>

    <h2>What we collect</h2>
    <ul>
      <li><b>Account details:</b> your username, email address and password. Your password is stored only as a secure scramble (a hash), so nobody can read it, us included.</li>
      <li><b>Google sign-in:</b> if you sign in with Google, Google tells us your Google account&apos;s id, email address and name. We use the name only to suggest a username. We never see your Google password or anything else in your Google account.</li>
      <li><b>Profile:</b> the picture and motto you choose to add.</li>
      <li><b>Game data:</b> your class, league, points, rating, duels and their rounds, items, coins and gems, quests, friends, and the letters the game sends you.</li>
      <li><b>Activity:</b> when you joined and when you last played.</li>
      <li><b>Reports:</b> if you report another player, your report and its reason. The player you reported does not see who reported them.</li>
      <li><b>Notifications:</b> if you turn on notifications, a device address that your browser's notification service gives us.</li>
      <li><b>Network address:</b> your IP address is used for a short time to slow down repeated wrong passwords and spam sign-ups. Our hosting providers may also keep it in their logs for a limited time.</li>
    </ul>

    <h2>Why we use it</h2>
    <ul>
      <li>To run your account and sign you in.</li>
      <li>To match you with other players, run duels, and show leaderboards and the Hall of Fame. Your username, picture, motto, class, league and record are public to other players.</li>
      <li>To send you emails you ask for, such as a password reset link. We do not send marketing emails.</li>
      <li>To keep the game fair and safe: stopping cheating, spam and abuse.</li>
    </ul>

    <h2>Where it is stored</h2>
    <p>We use a few services to run the game. They only handle your data to provide their service to us:</p>
    <ul>
      <li>Supabase (the database, in the EU).</li>
      <li>Render (the game server, in the EU).</li>
      <li>Vercel (the website).</li>
      <li>Brevo (sending emails).</li>
      <li>Google (only if you choose &quot;Sign in with Google&quot;).</li>
      <li>If you turn on notifications: your browser&apos;s notification service, such as Google, Apple or Mozilla.</li>
    </ul>
    <p>Your login is kept in your own browser&apos;s storage so you stay signed in. We do not use cookies for advertising or tracking.</p>

    <h2>How long we keep it</h2>
    <p>We keep your data while you have an account. If you delete your account, your name, email, picture, motto, friends and letters are removed straight away. Your past duels stay, under an anonymous name, so your opponents&apos; records still add up. Database backups are kept for up to 30 days, then deleted.</p>

    <h2>Your rights</h2>
    <p>You can see and change most of your details in your profile, and delete your account there: open your profile, scroll to <b>Account</b> and choose <b>Delete account</b>. You can also ask us for a copy of your data, ask us to correct it, or ask us to delete your account by writing to <Contact />. Depending on where you live, you may also have the right to complain to your data protection authority.</p>

    <h2>Children</h2>
    <p>Rune Duel is for players aged 13 and over. If you believe a child under 13 has made an account, contact us and we will remove it.</p>

    <h2>Changes</h2>
    <p>If we change this policy, we will update the date at the top. For big changes we will also tell players in the game.</p>

    <h2>Contact</h2>
    <p>Questions about your privacy: <Contact />.</p>
  </LegalPage>;
}
