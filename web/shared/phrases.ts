import type { Option } from './controls';
import { codeOf } from './languages';

export const PHRASES: [Option, ...Option[]] = [
  { id: 'Dobrý den, vítejte u našeho pořadu.', label: 'Greeting' },
  { id: 'Řekl, že přijde zítra ráno, ale nepřišel.', label: 'Statement' },
  { id: 'Můžete mi prosím říct, kudy se dostanu na nádraží?', label: 'Question' },
  { id: 'To je opravdu skvělá zpráva, moc vám gratuluji!', label: 'Excitement' },
  { id: 'Vstupenka stojí dvě stě padesát korun a sleva je patnáct procent.', label: 'Numbers' },
  { id: 'Tři sta třiatřicet stříbrných křepelek přeletělo přes střechy.', label: 'Hard sounds' },
];

const ENGLISH = [
  { id: 'Hello, and welcome to our show.', label: 'Greeting' },
  { id: 'He said he would come tomorrow morning, but he never did.', label: 'Statement' },
  { id: 'Could you please tell me how to get to the station?', label: 'Question' },
  { id: 'That is wonderful news, congratulations!', label: 'Excitement' },
  { id: 'The ticket costs two hundred and fifty dollars, with a fifteen percent discount.', label: 'Numbers' },
  { id: 'The thirty-three thieves thought that they thrilled the throne throughout Thursday.', label: 'Hard sounds' },
];

export const phrasesIn = (language: string) => ({ cs: PHRASES, en: ENGLISH })[codeOf(language)] ?? [];
