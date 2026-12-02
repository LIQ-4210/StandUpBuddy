import asyncio
import os
import edge_tts

BASE_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
VOICES_ROOT = os.path.join(BASE_DIR, "Assets", "Voices")

PACKS = {
    "xiaoyi": {
        "voice": "zh-CN-XiaoyiNeural",
        "rate": "+5%",
        "pitch": "+2Hz",
        "lines": {
            "sit_up_1": "叮咚！四十分钟到啦！快把屁股从椅子上拔起来，站立十分钟，腰椎会给你点赞的！",
            "sit_up_2": "报告主人，久坐警报拉响啦！快站起来扭一扭、喝口水，别跟椅子谈恋爱了！",
            "sit_up_3": "站立时间到咯！起来溜达十分钟，思路瞬间起飞，不许偷偷赖在椅子上哦！",
            "sit_up_4": "喂喂喂，坐太久啦！快起身舒展一下老腰，站够时间才准坐回去！",
            "stand_done_1": "哇塞，太棒了！站够十分钟啦，快优雅落座奖励自己四十分钟吧！",
            "stand_done_2": "耶！站立任务满分达成！喝口水，继续坐在工位上输出爆棚！",
            "stand_done_3": "站立能量已充满！今天距离健康达人又近了一大步，请放心坐下吧！",
            "early_sit_1": "哼哼，提前坐下被我抓到啦！已按站立比例缩短下次静坐时间，等会要早点起来哦！",
            "early_sit_2": "收到！虽然这次没站满十分钟，但咱们公平按比例扣减坐立时间，绝不让你少站！",
            "overdue_1": "警报警报！你已经超时坐着好几分钟啦，快站起来拯救你的小蛮腰！",
            "overdue_2": "椅子都在哭啦，快站起来活动活动吧，真的只要十分钟！",
            "morning": "早安打工人！九点开工啦，先专心坐一会儿，四十分钟后我准时叫你起来活动！",
            "lunch": "十二点到咯，午休时间！快去干饭休息，下午一点半我再继续陪你！",
            "afternoon": "下午一点半开工啦！午休结束，新的一轮元气计时开始，加油加油！",
            "unmute": "静音结束，元气小助手重新上线，语音提醒已自动恢复啦！",
            "test": "哈喽！我是元气甜妹晓伊，以后每坐四十分钟，我就甜甜地提醒你起来站十分钟哦！",
        },
    },
    "xiaobei": {
        "voice": "zh-CN-liaoning-XiaobeiNeural",
        "rate": "+4%",
        "pitch": "+0Hz",
        "lines": {
            "sit_up_1": "哎呀妈呀，都坐四十分钟了！赶紧麻溜儿地站起来溜达十分钟，别等腰疼再后悔！",
            "sit_up_2": "老铁，屁股跟椅子焊死啦？快站起来抻抻腰、喝口水，十分钟眨眼就过去！",
            "sit_up_3": "叮咚！起来站会儿呗，站十分钟不吃亏，整天坐着那腰椎可真顶不住啊！",
            "sit_up_4": "到点儿啦到点儿啦！快离座起立，活动活动筋骨，咱一天必须站够量！",
            "stand_done_1": "哎哟不错啊！这波十分钟站得稳稳当当的，赶紧坐下歇四十分钟吧！",
            "stand_done_2": "漂亮！十分钟任务圆满拿下，坐回去继续干活，必须给你点个大赞！",
            "stand_done_3": "太硬核了！站立达标，这回坐下保证腰不酸腿不疼，干啥都带劲！",
            "early_sit_1": "咋这就坐下了呢？行吧，那下回坐着的时间我可按比例给你掐短咯，不能偷懒啊！",
            "early_sit_2": "好家伙，提前收工啊？下轮静坐时间已经等比例缩水啦，待会我准时喊你起来！",
            "overdue_1": "还坐着呢？！超时好几分钟了，快起来站会儿，听劝！",
            "overdue_2": "再坐下去椅子都要抗议了，赶紧站起来晃悠两步！",
            "morning": "早上好呀！九点整开工大吉，先坐着干活，四十分钟后我喊你起来伸懒腰！",
            "lunch": "十二点了，干饭时间到！先歇会儿好好吃饭，下午一点半咱再接着整！",
            "afternoon": "一点半啦，午休结束！精神抖擞开工了，新一轮计时走起！",
            "unmute": "会议静音结束啦，小北又回来唠叨你站立了哈！",
            "test": "哈喽老铁！我是东北喜剧人晓北，以后到点我就喊你站起来，保证让你一天站得明明白白！",
        },
    },
    "xiaoxiao": {
        "voice": "zh-CN-XiaoxiaoNeural",
        "rate": "+2%",
        "pitch": "+0Hz",
        "lines": {
            "sit_up_1": "工作辛苦啦，已经坐了四十分钟了。站起来活动十分钟，看看远处，放松一下肩颈吧。",
            "sit_up_2": "温馨提醒，站立的时间到了。起来喝杯温水，舒展一下身体，效率会更高哦。",
            "sit_up_3": "四十分钟已经过去啦，离开座椅站立十分钟，给身体一个温柔的小休息。",
            "sit_up_4": "该起身站一站啦，保持好体态，十分钟后我们再继续。",
            "stand_done_1": "真棒，已经顺利站够十分钟啦。请安心坐下，开启接下来的四十分钟吧。",
            "stand_done_2": "站立目标完成得很好，喝口水，继续从容工作吧。",
            "stand_done_3": "十分钟站立圆满结束，你今天的健康进度又前进了一大步。",
            "early_sit_1": "好哦，你提前坐下了。系统已经按照这次站立的比例，贴心缩短了下次静坐的时长。",
            "early_sit_2": "没关系，下次静坐时间已经等比例调短啦，我们一起慢慢把今天的站立目标凑够。",
            "overdue_1": "已经超时坐了一会儿了，记得快点起身站立一下哦。",
            "overdue_2": "别忙忘了时间，站起来舒展一下吧，身体会感谢你的。",
            "morning": "早上好，九点上班时间到了。新的一天祝你顺利，四十分钟后我会轻声提醒你站立。",
            "lunch": "中午十二点了，午休时间开始。好好吃饭、闭目养神，下午一点半我再继续陪伴你。",
            "afternoon": "下午一点半了，午休结束。调整一下坐姿，我们开始下午的节奏吧。",
            "unmute": "静音时段已结束，语音提醒已经自动恢复为您服务。",
            "test": "你好，我是晓晓。很高兴陪你一起工作，到点我会温柔地提醒你站起来放松一下。",
        },
    },
    "yunxi": {
        "voice": "zh-CN-YunxiNeural",
        "rate": "+4%",
        "pitch": "+0Hz",
        "lines": {
            "sit_up_1": "兄弟，已经专注坐了四十分钟！现在起来站立十分钟，拉伸一下，状态更炸裂！",
            "sit_up_2": "站立时间到！起身走动十分钟，喝口水换个脑子，回来思路更清晰！",
            "sit_up_3": "能量提示：久坐四十分钟已达上限，请立即切换站立模式十分钟！",
            "sit_up_4": "叮！该离开椅子了，站起来挺直腰板活动十分钟，冲鸭！",
            "stand_done_1": "漂亮！十分钟站立稳稳达标，坐下享受四十分钟的专注时光吧！",
            "stand_done_2": "满分拿下！站立完成，能量已刷新，继续高效推进！",
            "stand_done_3": "太强了，这轮站立完美收官！放心落座，下一波四十分钟开始！",
            "early_sit_1": "提前坐下啦？没问题，系统已按比例缩短下次静坐时间，确保今天一定站够量！",
            "early_sit_2": "收到！这次坐立时间已等比例缩减，一会我再提前叫你起身补上！",
            "overdue_1": "注意注意，已经超时坐了好几分钟了，快站起来活动一下！",
            "overdue_2": "别卷太狠啦，先站起来十分钟保护一下腰椎！",
            "morning": "早安！九点整准时开工，今天也要高效又健康，四十分钟后见！",
            "lunch": "十二点了，午休自动暂停！先去好好吃顿午饭，下午一点半准时恢复。",
            "afternoon": "下午一点半开工！午休充完电，继续保持站坐平衡的节奏！",
            "unmute": "会议静音已结束，语音提醒重新开启，随时为你报时！",
            "test": "哈喽！我是阳光搭子云希，以后到点我就喊你起来活动，绝不让你久坐伤身！",
        },
    },
}


async def generate_all():
    tasks = []
    sem = asyncio.Semaphore(6)

    async def synth_one(pack_id, voice, rate, pitch, key, text):
        out_dir = os.path.join(VOICES_ROOT, pack_id)
        os.makedirs(out_dir, exist_ok=True)
        out_path = os.path.join(out_dir, f"{key}.mp3")
        async with sem:
            for attempt in range(3):
                try:
                    comm = edge_tts.Communicate(text, voice, rate=rate, pitch=pitch)
                    await comm.save(out_path)
                    if os.path.getsize(out_path) > 1000:
                        return out_path
                except Exception as e:
                    if attempt == 2:
                        raise RuntimeError(f"Failed {pack_id}/{key}: {e}")
                    await asyncio.sleep(1.0)
        return out_path

    for pack_id, cfg in PACKS.items():
        for key, text in cfg["lines"].items():
            tasks.append(synth_one(pack_id, cfg["voice"], cfg["rate"], cfg["pitch"], key, text))

    results = await asyncio.gather(*tasks)
    print(f"GENERATED {len(results)} MP3 files successfully.")


if __name__ == "__main__":
    asyncio.run(generate_all())
