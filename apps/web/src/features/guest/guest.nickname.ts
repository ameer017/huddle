/** Same limits the API enforces, counted after trimming spaces at either end. */
export const NICKNAME_MIN = 3;
export const NICKNAME_MAX = 20;

export function nicknameLength(nickname: string): number {
  return nickname.trim().length;
}

export function isValidNickname(nickname: string): boolean {
  const length = nicknameLength(nickname);
  return length >= NICKNAME_MIN && length <= NICKNAME_MAX;
}

/**
 * Word lists for random nicknames. Kept in English on purpose: a nickname is a name other people see,
 * whatever language they use the app in.
 */
const adjectives = ["Calm", "Sunny", "Brave", "Quiet", "Lucky", "Clever", "Gentle", "Swift", "Cosy", "Bold", "Merry", "Witty", "Mellow", "Bright", "Breezy", "Jolly"];
const animals = ["Otter", "Panda", "Heron", "Lynx", "Puffin", "Badger", "Gecko", "Koala", "Falcon", "Walrus", "Bison", "Moth", "Robin", "Marten", "Ibis", "Yak"];

const index = (length: number, random: () => number) => Math.min(length - 1, Math.floor(random() * length));

/** "Calm Otter". Never repeats `current`, so the dice button always changes something. */
export function randomNickname(random: () => number = Math.random, current?: string): string {
  const adjective = adjectives[index(adjectives.length, random)];
  let animal = index(animals.length, random);
  if (`${adjective} ${animals[animal]}` === current) animal = (animal + 1) % animals.length;
  return `${adjective} ${animals[animal]}`;
}
