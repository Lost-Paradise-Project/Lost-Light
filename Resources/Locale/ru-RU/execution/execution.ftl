execution-verb-name = Казнить
execution-verb-message = Используйте своё оружие, чтобы казнить кого-то.

# All the below localisation strings have access to the following variables
# attacker (the person committing the execution)
# victim (the person being executed)
# weapon (the weapon used for the execution)

execution-popup-melee-initial-internal = Вы прикладываете { $weapon } к горлу { $victim }.
execution-popup-melee-initial-external = { CAPITALIZE($attacker) } прикладывает свой { $weapon } к горлу { $victim }.
execution-popup-melee-complete-internal = Вы перерезаете горло { $victim }!
execution-popup-melee-complete-external = { CAPITALIZE($attacker) } перерезает горло { $victim }!

execution-popup-self-initial-internal = Вы приставляете { THE($weapon) } к собственному горлу.
execution-popup-self-initial-external = { CAPITALIZE(THE($attacker)) } приставляет { $weapon } к собственному горлу.
execution-popup-self-complete-internal = Вы перерезаете себе горло!
execution-popup-self-complete-external = { CAPITALIZE(THE($attacker)) } перерезает себе горло!
