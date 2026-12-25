import { createHubConnectionFactory, type RoomConnection, type RoomConnectionFactory } from "@/features/rooms/rooms.hub";

/** The lobby connection: the API pushes "MatchFound" and "TicketChanged" on it while you wait. */
export type LobbyConnection = RoomConnection;
export type LobbyConnectionFactory = RoomConnectionFactory;

export const createLobbyConnection: LobbyConnectionFactory = createHubConnectionFactory("/hubs/lobby");
