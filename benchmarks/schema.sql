CREATE TABLE `budget` (
	`slot` integer PRIMARY KEY NOT NULL,
	`used` integer NOT NULL,
	`minute` integer NOT NULL
);
--> statement-breakpoint
CREATE TABLE `reports` (
	`id` integer PRIMARY KEY AUTOINCREMENT NOT NULL,
	`title` text NOT NULL,
	`game` text NOT NULL,
	`engine` integer NOT NULL,
	`api` integer NOT NULL,
	`payload` text NOT NULL
);
--> statement-breakpoint
CREATE UNIQUE INDEX `reports_payload_unique` ON `reports` (`payload`);--> statement-breakpoint
CREATE INDEX `title_sort` ON `reports` (`title`,`id`);--> statement-breakpoint
CREATE INDEX `game_reports` ON `reports` (`game`,`engine`,`api`);